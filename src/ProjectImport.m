#import "ProjectImport.h"
#import "Localization.h"
#import <sys/stat.h>
#import <fcntl.h>
#import <unistd.h>
#import <dirent.h>
#import <errno.h>
#import <sys/file.h>
#import <stdio.h>

// No buffered reads: reading ahead could consume prompt/configuration fields after the prefix.
typedef struct { int fd; NSUInteger bytes; BOOL failed; } PrefixReader;
static int Next(PrefixReader *r) {
    if (r->bytes >= 32768) { r->failed = YES; return -1; }
    unsigned char c; ssize_t n;
    do { n = read(r->fd,&c,1); } while (n < 0 && errno == EINTR);
    if (n != 1) { r->failed = YES; return -1; }
    r->bytes++; return c;
}
static int Nonspace(PrefixReader *r) {
    int c; do { c = Next(r); } while (c == ' ' || c == '\n' || c == '\r' || c == '\t'); return c;
}
static NSString *StringAfterQuote(PrefixReader *r, NSUInteger limit) {
    NSMutableData *data = [NSMutableData dataWithBytes:"\"" length:1]; BOOL escaped = NO;
    for (NSUInteger i = 0; i < limit; i++) {
        int value = Next(r); if (value < 0) return nil;
        unsigned char c = value; [data appendBytes:&c length:1];
        if (c == '"' && !escaped) {
            id text = [NSJSONSerialization JSONObjectWithData:data options:NSJSONReadingFragmentsAllowed error:nil];
            return [text isKindOfClass:NSString.class] ? text : nil;
        }
        if (c < 32) return nil;
        escaped = c == '\\' && !escaped;
    }
    return nil;
}
static NSString *JSONString(PrefixReader *r, NSUInteger limit) {
    return Nonspace(r) == '"' ? StringAfterQuote(r,limit) : nil;
}
// Desktop 18 adds recordKind before the same identifying fields. Only lookup needs to distinguish other kinds.
static NSString *ReadRecordSession(PrefixReader *r, BOOL *knownKind) {
    if (Nonspace(r) != '{') return nil;
    NSString *key = JSONString(r,64);
    if ([key isEqual:@"recordKind"]) {
        if (Nonspace(r) != ':') return nil;
        NSString *kind = JSONString(r,64);
        if (!kind || (!knownKind && ![kind isEqual:@"ccd"]) || Nonspace(r) != ',') return nil;
        if (knownKind) *knownKind = [kind isEqual:@"ccd"];
        key = JSONString(r,64);
    } else if (knownKind) *knownKind = YES;
    if (![key isEqual:@"sessionId"] || Nonspace(r) != ':') return nil;
    return JSONString(r,64);
}
static BOOL UUIDString(NSString *text) { return text.length == 36 && [[NSUUID alloc] initWithUUIDString:text] != nil; }
static BOOL SessionName(NSString *text) {
    return text.length == 42 && [text hasPrefix:@"local_"] && UUIDString([text substringFromIndex:6]);
}
static NSString *ReadPathPrefix(int fd, NSString *session) {
    PrefixReader r = {fd,0,NO};
    if (![ReadRecordSession(&r,NULL) isEqual:session] || Nonspace(&r) != ',') return nil;
    NSString *key = JSONString(&r,64);
    if ([key isEqual:@"cliSessionId"]) {
        if (Nonspace(&r) != ':' || !UUIDString(JSONString(&r,64)) || Nonspace(&r) != ',') return nil;
        key = JSONString(&r,64);
    }
    if (![key isEqual:@"cwd"] || Nonspace(&r) != ':') return nil;
    NSString *cwd = JSONString(&r,24578);
    if (!cwd || cwd.length > 4096 || Nonspace(&r) != ',' || ![JSONString(&r,64) isEqual:@"originCwd"] || Nonspace(&r) != ':') return nil;
    NSString *origin = JSONString(&r,24578);
    if (!origin || origin.length > 4096) return nil;
    int delimiter = Nonspace(&r);
    if (r.failed || (delimiter != ',' && delimiter != '}')) return nil;
    // Stop here, even if additional fields might contain more folders. Never inspect their values.
    return origin.length ? origin : cwd;
}
static BOOL SafeDirectory(int fd, BOOL owned) {
    struct stat s;
    return fd >= 0 && fstat(fd,&s) == 0 && S_ISDIR(s.st_mode) && (!owned || (s.st_uid == getuid() && !(s.st_mode & 0022)));
}
static int ChildDirectory(int parent, NSString *name) {
    int fd = openat(parent,name.fileSystemRepresentation,O_RDONLY|O_DIRECTORY|O_NOFOLLOW|O_CLOEXEC|O_NONBLOCK);
    if (fd >= 0 && !SafeDirectory(fd,YES)) { close(fd); errno = EPERM; return -1; }
    return fd;
}
static int ProfileDirectory(NSString *path) {
    if (!path.isAbsolutePath || ![path isEqual:path.stringByStandardizingPath]) { errno = EINVAL; return -1; }
    int fd = open("/",O_RDONLY|O_DIRECTORY|O_CLOEXEC);
    for (NSString *part in path.pathComponents) {
        if ([part isEqual:@"/"]) continue;
        int next = openat(fd,part.fileSystemRepresentation,O_RDONLY|O_DIRECTORY|O_NOFOLLOW|O_CLOEXEC|O_NONBLOCK);
        int problem = errno; close(fd); fd = next; errno = problem;
        if (fd < 0) return -1;
        struct stat s;
        // Shared writable ancestors could redirect the read even when not symlinks.
        if (fstat(fd,&s) != 0 || !S_ISDIR(s.st_mode) || (s.st_mode & 0022)) { close(fd); errno = EPERM; return -1; }
    }
    if (!SafeDirectory(fd,YES)) { if (fd >= 0) close(fd); errno = EPERM; return -1; }
    return fd;
}
static NSString *Identity(NSString *path) {
    struct stat s; if (stat(path.fileSystemRepresentation,&s) != 0) return path;
    return [NSString stringWithFormat:@"%llu:%llu",(unsigned long long)s.st_dev,(unsigned long long)s.st_ino];
}
BOOL ProjectNeedsManualImport(NSString *path, NSString *home) {
    if ([path isEqual:@"/"] || [path isEqual:home.stringByResolvingSymlinksInPath]) return YES;
    for (NSString *root in @[@"/tmp",@"/private/tmp",@"/var/tmp",@"/private/var/tmp",@"/var/folders",@"/private/var/folders",NSTemporaryDirectory().stringByResolvingSymlinksInPath]) {
        NSString *normal = [root hasSuffix:@"/"] ? [root substringToIndex:root.length-1] : root;
        if ([path isEqual:normal] || [path hasPrefix:[normal stringByAppendingString:@"/"]]) return YES;
    }
    return NO;
}

typedef struct { NSUInteger entries, records, matched, format, unreadable, rejected, missing, denied, protected, manual; BOOL limited; } ScanCounts;
static BOOL SameImportSource(int directory, NSString *name, struct stat before) {
    // The open descriptor still names the old file after Claude saves by atomic replacement.
    struct stat after;
    return fstatat(directory,name.fileSystemRepresentation,&after,AT_SYMLINK_NOFOLLOW) == 0 &&
        after.st_dev == before.st_dev && after.st_ino == before.st_ino && after.st_nlink == 1 &&
        after.st_uid == before.st_uid && after.st_mode == before.st_mode && after.st_size == before.st_size &&
        after.st_mtimespec.tv_sec == before.st_mtimespec.tv_sec && after.st_mtimespec.tv_nsec == before.st_mtimespec.tv_nsec &&
        after.st_ctimespec.tv_sec == before.st_ctimespec.tv_sec && after.st_ctimespec.tv_nsec == before.st_ctimespec.tv_nsec;
}
static void ScanLevel(int directory, NSUInteger level, NSInteger account, ProjectStore *validator, NSString *home,
                      NSMutableDictionary *candidates, ScanCounts *counts) {
    int copy = dup(directory);
    DIR *stream = copy < 0 ? NULL : fdopendir(copy);
    if (!stream) { if (copy >= 0) close(copy); counts->unreadable++; return; }
    struct dirent *entry;
    while (YES) {
        errno = 0; entry = readdir(stream);
        if (!entry) { if (errno) counts->unreadable++; break; }
        NSString *name = [NSString stringWithUTF8String:entry->d_name];
        if (!name || [name isEqual:@"."] || [name isEqual:@".."]) continue;
        if (++counts->entries > 20000 || counts->records >= 5000) { counts->limited = YES; break; }
        if (level < 2) {
            if (!UUIDString(name)) continue;
            int child = ChildDirectory(directory,name);
            if (child < 0) { counts->unreadable++; continue; }
            ScanLevel(child,level+1,account,validator,home,candidates,counts); close(child);
            if (counts->limited) break;
            continue;
        }
        if (![name.pathExtension isEqual:@"json"] || !SessionName(name.stringByDeletingPathExtension)) continue;
        counts->records++;
        int file = openat(directory,name.fileSystemRepresentation,O_RDONLY|O_NOFOLLOW|O_CLOEXEC|O_NONBLOCK);
        struct stat before;
        if (file < 0 || fstat(file,&before) != 0 || !S_ISREG(before.st_mode) || before.st_uid != getuid() || before.st_nlink != 1 || (before.st_mode & 0022)) {
            if (file >= 0) close(file); counts->unreadable++; continue;
        }
        NSString *path = ReadPathPrefix(file,name.stringByDeletingPathExtension);
        BOOL stable = SameImportSource(directory,name,before);
        close(file);
        if (!stable) { counts->unreadable++; continue; }
        if (!path) { counts->format++; continue; }
        NSString *failure = nil; path = [validator normalizeDirectory:path error:&failure];
        if (!path || ProjectNeedsManualImport(path,home)) {
            counts->rejected++;
            if (path) counts->manual++;
            else if ([failure isEqual:@"目录不存在"]) counts->missing++;
            else if ([failure isEqual:@"目录无权限"]) counts->denied++;
            else counts->protected++;
            continue;
        }
        counts->matched++;
        NSString *identity = Identity(path);
        NSMutableDictionary *candidate = candidates[identity];
        if (!candidate) { candidate = [@{@"path":path,@"accounts":[NSMutableSet set]} mutableCopy]; candidates[identity] = candidate; }
        [candidate[@"accounts"] addObject:@(account)];
    }
    closedir(stream);
}
NSDictionary *DiscoverProjects(NSArray<NSString *> *profiles, ProjectStore *validator, NSString *home) {
    NSMutableDictionary *candidates = [NSMutableDictionary dictionary]; NSMutableArray *summaries = [NSMutableArray array];
    ScanCounts counts = {0}; NSUInteger created = 0;
    for (NSUInteger i = 0; i < MIN(profiles.count,10); i++) {
        NSString *label = [NSString stringWithFormat:L(@"账号 %02lu"),(unsigned long)i+1];
        int profile = ProfileDirectory(profiles[i]);
        if (profile < 0) { if (errno != ENOENT) [summaries addObject:[label stringByAppendingString:L(@"：目录无法安全访问，未识别")]]; continue; }
        created++;
        if (counts.limited) { close(profile); [summaries addObject:[label stringByAppendingString:L(@"：已达扫描上限，未识别")]]; continue; }
        int root = ChildDirectory(profile,@"claude-code-sessions"); int problem = errno; close(profile);
        if (root < 0) { [summaries addObject:[label stringByAppendingString:problem == ENOENT ? L(@"：未找到支持的本地记录，不代表没有项目") : L(@"：记录目录不可安全访问，未识别")]]; continue; }
        ScanCounts previous = counts;
        ScanLevel(root,0,i+1,validator,home,candidates,&counts); close(root);
        [summaries addObject:[NSString stringWithFormat:L(@"%@：路径 %lu · 格式跳过 %lu · 读取失败 %lu · 失效/受限 %lu%@"),label,
            (unsigned long)(counts.matched-previous.matched),(unsigned long)(counts.format-previous.format),
            (unsigned long)(counts.unreadable-previous.unreadable),(unsigned long)(counts.rejected-previous.rejected),counts.limited ? L(@" · 达到上限") : @""]];
        if (counts.rejected > previous.rejected) [summaries addObject:[NSString stringWithFormat:L(@"  跳过详情：不存在 %lu · 无权限 %lu · 路径受限 %lu · 需手动添加 %lu"),
            (unsigned long)(counts.missing-previous.missing),(unsigned long)(counts.denied-previous.denied),
            (unsigned long)(counts.protected-previous.protected),(unsigned long)(counts.manual-previous.manual)]];
    }
    if (!summaries.count) [summaries addObject:L(@"未找到已创建的账号目录。")];
    NSMutableArray *rows = [NSMutableArray array];
    for (NSDictionary *candidate in candidates.allValues) [rows addObject:@{@"path":candidate[@"path"],@"accounts":[[candidate[@"accounts"] allObjects] sortedArrayUsingSelector:@selector(compare:)]}];
    [rows sortUsingComparator:^NSComparisonResult(NSDictionary *a, NSDictionary *b) { return [a[@"path"] compare:b[@"path"]]; }];
    return @{@"candidates":rows,@"summaries":summaries,@"created":@(created),@"limited":@(counts.limited)};
}
NSArray *PrepareProjectImport(ProjectStore *store, NSArray<NSString *> *paths, NSString *home, NSUInteger *skipped) {
    NSMutableArray *rows = store.projects.mutableCopy; NSMutableSet *seen = [NSMutableSet set]; NSUInteger ignored = 0;
    for (NSDictionary *row in rows) [seen addObject:Identity(row[@"path"])];
    for (NSString *path in paths) {
        NSString *normal = [store normalizeDirectory:path error:nil];
        if (!normal || ![normal isEqual:path] || ProjectNeedsManualImport(normal,home) || [seen containsObject:Identity(normal)]) { ignored++; continue; }
        [seen addObject:Identity(normal)];
        NSString *name = normal.lastPathComponent;
        if (name.length > 200) {
            NSRange last = [name rangeOfComposedCharacterSequenceAtIndex:199];
            name = [name substringToIndex:NSMaxRange(last) <= 200 ? 200 : last.location];
        }
        [rows addObject:@{@"id":NSUUID.UUID.UUIDString,@"name":name,@"group":@"",@"path":normal,@"lastAccount":@0}];
    }
    if (skipped) *skipped = ignored;
    return rows;
}

// why (optional, report text, Chinese only) says what made the whole level unsafe; UUID names are identifiers and never put in it.
static NSArray<NSString *> *RegistrationChildrenWhy(int parent, NSString **why) {
    int copy = dup(parent); DIR *stream = copy < 0 ? NULL : fdopendir(copy);
    if (!stream) { if (copy >= 0) close(copy); if (why) *why = @"目录无法读取"; return nil; }
    NSMutableArray *names = [NSMutableArray array]; NSString *failed = nil; NSUInteger entries = 0;
    struct dirent *entry;
    rewinddir(stream); // The dup shares the offset with the caller's descriptor.
    while (YES) {
        errno = 0; entry = readdir(stream);
        if (!entry) { if (errno) failed = @"目录读取出错"; break; }
        NSString *part = [NSString stringWithUTF8String:entry->d_name];
        if ([part isEqual:@"."] || [part isEqual:@".."]) continue;
        struct stat info;
        if (!part) { failed = @"有无法识别编码的条目"; break; }
        if (++entries > 20000) { failed = @"条目超过 20000 个"; break; }
        if (fstatat(parent,entry->d_name,&info,AT_SYMLINK_NOFOLLOW) != 0) { failed = @"有无法读取的条目"; break; }
        if (!UUIDString(part)) {
            if (S_ISDIR(info.st_mode) || S_ISLNK(info.st_mode)) { failed = [NSString stringWithFormat:S_ISLNK(info.st_mode) ? @"有链接「%@」" : @"有不认识的文件夹「%@」",part]; break; }
            continue;
        }
        [names addObject:part];
    }
    rewinddir(stream);
    closedir(stream);
    if (failed && why) *why = failed;
    return failed ? nil : names;
}
static NSArray<NSString *> *RegistrationChildren(int parent) { return RegistrationChildrenWhy(parent,NULL); }
// The account level may hold several sign-ins; the same organization under two accounts is still ambiguous, so it is refused.
static int OrganizationDirectory(int root, NSString *organization, NSUInteger *total) {
    NSArray *accounts = RegistrationChildren(root);
    int found = -1; NSUInteger count = 0; BOOL failed = !accounts;
    for (NSString *name in accounts) {
        int account = ChildDirectory(root,name);
        NSArray *organizations = account >= 0 ? RegistrationChildren(account) : nil;
        count += organizations.count;
        if (!organizations) failed = YES;
        for (NSString *candidate in organizations) {
            int folder = ChildDirectory(account,candidate);
            if (folder < 0) { failed = YES; break; }
            if (![candidate isEqual:organization]) close(folder);
            else if (found >= 0) { close(folder); failed = YES; break; }
            else found = folder;
        }
        if (account >= 0) close(account);
        if (failed) break;
    }
    if (failed && found >= 0) { close(found); found = -1; }
    if (total) *total = failed ? 0 : count;
    return found;
}
static int RegistrationDirectory(NSString *profile, NSString *organization) {
    int fd = ProfileDirectory(profile); if (fd < 0) return -1;
    int next = ChildDirectory(fd,@"claude-code-sessions"); close(fd); fd = next;
    if (organization) {
        next = fd >= 0 ? OrganizationDirectory(fd,organization,NULL) : -1;
        if (fd >= 0) close(fd);
        return next;
    }
    for (NSUInteger level = 0; fd >= 0 && level < 2; level++) {
        NSArray *names = RegistrationChildren(fd);
        next = names.count == 1 ? ChildDirectory(fd,names[0]) : -1; close(fd); fd = next;
    }
    return fd;
}
// stamp (nanoseconds, 0 for none) is set and checked before publication, so a copy never appears with another time.
static NSString *WriteTemporary(int directory, NSString *temporary, NSData *data, long long stamp) {
    int file = openat(directory,temporary.fileSystemRepresentation,O_WRONLY|O_CREAT|O_EXCL|O_NOFOLLOW|O_CLOEXEC,0600);
    if (file < 0) return L(@"无法独占创建临时文件。");
    const char *bytes = data.bytes; NSUInteger written = 0;
    while (written < data.length) {
        ssize_t n = write(file,bytes+written,data.length-written);
        if (n < 0 && errno == EINTR) continue;
        if (n <= 0) break;
        written += (NSUInteger)n;
    }
    BOOL ready = written == data.length && fsync(file) == 0;
    if (ready && stamp > 0) {
        struct timespec time = {(time_t)(stamp/1000000000LL),(long)(stamp%1000000000LL)}, times[2] = {time,time}; struct stat info;
        if (futimens(file,times) != 0 || fstat(file,&info) != 0 || info.st_mtimespec.tv_sec*1000000000LL+info.st_mtimespec.tv_nsec != stamp) { close(file); return L(@"无法保留来源会话的修改时间。"); }
    }
    close(file);
    return ready ? nil : L(@"写入失败，原有文件未覆盖。");
}
// Compatibility is judged by format, not version (SPEC 写入, 2026-11-04): with existing records, at least one must start with
// sessionId, cliSessionId, cwd, originCwd in that order; no records yet passes on the folder layout alone.
static BOOL RecordFormatKnown(int records) {
    int copy = dup(records); DIR *stream = copy >= 0 ? fdopendir(copy) : NULL; BOOL any = NO, known = NO; NSUInteger entries = 0;
    if (!stream) { if (copy >= 0) close(copy); return NO; }
    rewinddir(stream);
    for (struct dirent *entry; !known && (entry = readdir(stream)); ) {
        NSString *name = [NSString stringWithUTF8String:entry->d_name];
        if (![name hasPrefix:@"local_"] || ![name hasSuffix:@".json"]) continue;
        if (++entries > 5000) { any = YES; break; }
        int file = openat(records,entry->d_name,O_RDONLY|O_NOFOLLOW|O_NONBLOCK|O_CLOEXEC); struct stat info;
        if (file < 0 || fstat(file,&info) != 0 || !S_ISREG(info.st_mode) || info.st_uid != getuid() || info.st_nlink != 1 || (info.st_mode & 0022) || info.st_size > 8*1024*1024) { if (file >= 0) close(file); any = YES; continue; } // Unreadable counts as unknown, not as absent.
        PrefixReader r = {file,0,NO};
        known = ReadRecordSession(&r,NULL) && Nonspace(&r) == ',' &&
            [JSONString(&r,64) isEqual:@"cliSessionId"] && Nonspace(&r) == ':' && JSONString(&r,64) && Nonspace(&r) == ',' &&
            [JSONString(&r,64) isEqual:@"cwd"] && Nonspace(&r) == ':' && JSONString(&r,4096) && Nonspace(&r) == ',' &&
            [JSONString(&r,64) isEqual:@"originCwd"] && Nonspace(&r) == ':';
        any = YES; close(file);
    }
    rewinddir(stream); // The dup shares the directory offset with the caller's descriptor; later scans must start at the top.
    closedir(stream);
    return known || !any;
}
BOOL SessionRecordFormatKnown(NSString *directory) {
    int fd = open(directory.fileSystemRepresentation,O_RDONLY|O_DIRECTORY|O_NOFOLLOW|O_CLOEXEC);
    if (fd < 0) return NO;
    BOOL known = RecordFormatKnown(fd); close(fd); return known;
}
static NSString *PublishExclusive(int directory, NSString *name, NSData *data, long long stamp, NSString *(^guard)(void)) {
    NSString *temporary = [@".claude-launcher-session-" stringByAppendingString:NSUUID.UUID.UUIDString];
    NSString *failure = WriteTemporary(directory,temporary,data,stamp) ?: guard();
    if (!failure && renameatx_np(directory,temporary.fileSystemRepresentation,directory,name.fileSystemRepresentation,RENAME_EXCL) != 0)
        failure = L(@"无法原子发布新文件，未覆盖任何同名文件。");
    unlinkat(directory,temporary.fileSystemRepresentation,0);
    if (!failure) fsync(directory);
    return failure;
}
NSString *PublishSyncedSession(NSString *profile, NSString *organization, NSString *configFolder, NSString *slug, NSString *session,
                               NSData *transcript, NSData *record, long long stamp, NSString *(^guard)(void)) {
    NSString *failure = guard();
    if (failure) return failure;
    if (!UUIDString(session) || !slug.length || [slug containsString:@"/"]) return L(@"会话标识或项目目录名无效。");
    int records = RegistrationDirectory(profile,organization);
    if (records < 0) return L(@"目标账号的记录目录已变化或不安全，未写入。请重新同步。");
    if (!RecordFormatKnown(records)) { close(records); return L(@"目标账号的会话记录格式与启动器不兼容（Claude 可能改了格式），未写入。"); }
    int config = ProfileDirectory(configFolder), projects = -1, folder = -1;
    if (config >= 0) {
        projects = ChildDirectory(config,@"projects");
        if (projects < 0 && errno == ENOENT && mkdirat(config,"projects",0700) == 0) projects = ChildDirectory(config,@"projects");
    }
    if (projects >= 0) {
        folder = ChildDirectory(projects,slug);
        if (folder < 0 && errno == ENOENT && mkdirat(projects,slug.fileSystemRepresentation,0700) == 0) folder = ChildDirectory(projects,slug);
    }
    if (folder < 0) failure = L(@"目标账号的项目目录无法安全打开，未写入。");
    NSString *name = [session stringByAppendingString:@".jsonl"];
    if (!failure) failure = PublishExclusive(folder,name,transcript,stamp,guard);
    if (!failure) {
        failure = PublishExclusive(records,[NSString stringWithFormat:@"local_%@.json",session],record,0,guard);
        if (failure) unlinkat(folder,name.fileSystemRepresentation,0);
    }
    if (config >= 0) close(config);
    if (projects >= 0) close(projects);
    if (folder >= 0) close(folder);
    close(records);
    return failure;
}
// Finds the record whose cliSessionId is this session: a record the official client made may carry another local_ name.
// Only the leading identifiers of other records are read. A file that cannot be judged safely sets unsafe: it might be this one.
static NSString *RecordForSession(int records, NSString *session, NSMutableDictionary * __strong *value, BOOL *unsafe) {
    int copy = dup(records); DIR *stream = copy >= 0 ? fdopendir(copy) : NULL; NSString *found = nil;
    if (!stream) { if (copy >= 0) close(copy); *unsafe = YES; return nil; }
    rewinddir(stream);
    while (!*unsafe) {
        errno = 0;
        struct dirent *entry = readdir(stream);
        if (!entry) { if (errno) *unsafe = YES; break; }
        NSString *name = [NSString stringWithUTF8String:entry->d_name];
        if (![name hasPrefix:@"local_"] || ![name hasSuffix:@".json"]) continue;
        int file = openat(records,entry->d_name,O_RDONLY|O_NOFOLLOW|O_NONBLOCK|O_CLOEXEC); struct stat info;
        if (file < 0 || fstat(file,&info) != 0 || !S_ISREG(info.st_mode) || info.st_uid != getuid() || info.st_nlink != 1 || (info.st_mode & 0022) || info.st_size > 8*1024*1024) {
            *unsafe = YES;
            if (file >= 0) close(file);
            continue;
        }
        PrefixReader r = {file,0,NO};
        BOOL knownKind = NO;
        NSString *key = ReadRecordSession(&r,&knownKind) && Nonspace(&r) == ',' ? JSONString(&r,64) : nil;
        NSString *cli = nil;
        if (key && Nonspace(&r) == ':') {
            if ([key isEqual:@"cliSessionId"]) {
                int first = Nonspace(&r);
                if (first == '"') cli = StringAfterQuote(&r,64);
                else if (knownKind && first == 'n' && Next(&r) == 'u' && Next(&r) == 'l' && Next(&r) == 'l') cli = @"";
                int delimiter = Nonspace(&r);
                if (delimiter != ',' && delimiter != '}') cli = nil;
            } else if (knownKind && [key isEqual:@"cwd"]) cli = @""; // A Code record without a CLI session yet.
        }
        if (!cli) *unsafe = YES;
        else if ([cli caseInsensitiveCompare:session] == NSOrderedSame) {
            if (!knownKind || found || lseek(file,0,SEEK_SET) < 0) { close(file); *unsafe = YES; break; }
            NSData *data = [[[NSFileHandle alloc] initWithFileDescriptor:file closeOnDealloc:NO] readDataToEndOfFile];
            NSMutableDictionary *row = data ? [NSJSONSerialization JSONObjectWithData:data options:NSJSONReadingMutableContainers error:nil] : nil;
            if ([row isKindOfClass:NSDictionary.class] && [row[@"cliSessionId"] isEqual:cli] && (!row[@"recordKind"] || [row[@"recordKind"] isEqual:@"ccd"])) { found = name; *value = row; }
            else *unsafe = YES;
        }
        close(file);
    }
    closedir(stream);
    return *unsafe ? nil : found;
}
// The directory scan reads a fixed prefix, so the known fields stay first.
static NSData *RecordData(NSDictionary *record) {
    NSMutableArray *keys = [NSMutableArray array];
    for (NSString *key in @[@"recordKind",@"sessionId",@"cliSessionId",@"cwd",@"originCwd",@"title",@"createdAt",@"lastActivityAt",@"isArchived"]) if (record[key]) [keys addObject:key];
    NSMutableArray *rest = record.allKeys.mutableCopy; [rest removeObjectsInArray:keys];
    [keys addObjectsFromArray:[rest sortedArrayUsingSelector:@selector(compare:)]];
    NSMutableArray *fields = [NSMutableArray array];
    for (NSString *key in keys) {
        NSData *json = [NSJSONSerialization dataWithJSONObject:record[key] options:NSJSONWritingFragmentsAllowed|NSJSONWritingWithoutEscapingSlashes error:nil];
        NSData *name = [NSJSONSerialization dataWithJSONObject:key options:NSJSONWritingFragmentsAllowed error:nil];
        if (!json || !name) return nil;
        [fields addObject:[NSString stringWithFormat:@"%@:%@",[[NSString alloc] initWithData:name encoding:NSUTF8StringEncoding],[[NSString alloc] initWithData:json encoding:NSUTF8StringEncoding]]];
    }
    return [[NSString stringWithFormat:@"{%@}",[fields componentsJoinedByString:@","]] dataUsingEncoding:NSUTF8StringEncoding];
}
NSString *ReplaceSyncedSession(NSString *profile, NSString *organization, NSString *configFolder, NSString *slug, NSString *session,
                               NSData *transcript, NSData *record, long long stamp, NSDictionary *expected, NSURL *(^trash)(NSURL *path), NSString *(^guard)(void)) {
    NSString *failure = guard();
    if (failure) return failure;
    if (!UUIDString(session) || !slug.length || [slug containsString:@"/"]) return L(@"会话标识或项目目录名无效。");
    int records = RegistrationDirectory(profile,organization);
    if (records < 0) return L(@"目标账号的记录目录已变化或不安全，未写入。请重新同步。");
    if (!RecordFormatKnown(records)) { close(records); return L(@"目标账号的会话记录格式与启动器不兼容（Claude 可能改了格式），未写入。"); }
    int config = ProfileDirectory(configFolder), projects = config >= 0 ? ChildDirectory(config,@"projects") : -1, folder = projects >= 0 ? ChildDirectory(projects,slug) : -1;
    NSString *name = [session stringByAppendingString:@".jsonl"]; struct stat info, now;
    NSString *transcriptTemporary = nil, *recordTemporary = nil, *recordName = nil, *freshName = [NSString stringWithFormat:@"local_%@.json",session];
    if (folder < 0 || fstatat(folder,name.fileSystemRepresentation,&info,AT_SYMLINK_NOFOLLOW) != 0 || !S_ISREG(info.st_mode) || info.st_uid != getuid() || info.st_nlink != 1) failure = L(@"目标账号里的旧版本无法安全打开，未替换。");
    else if (info.st_mtimespec.tv_sec*1000000000LL+info.st_mtimespec.tv_nsec > stamp) failure = L(@"目标账号里的这条会话比来源更新，未替换。");
    // Changed after the list was read (an append can keep the time): what the user previewed no longer covers it.
    else if (expected && ([expected[@"stamp"] longLongValue] != info.st_mtimespec.tv_sec*1000000000LL+info.st_mtimespec.tv_nsec || [expected[@"size"] longLongValue] != info.st_size))
        failure = L(@"目标账号里的这条会话刚有变化，未替换。");
    if (!failure) {
        NSMutableDictionary *existing = nil, *fresh = [NSJSONSerialization JSONObjectWithData:record options:0 error:nil]; BOOL unsafe = NO;
        recordName = RecordForSession(records,session,&existing,&unsafe);
        if (unsafe) failure = L(@"无法安全确认目标会话对应的记录，未替换。");
        // That name holding another session's record is not ours to overwrite.
        else if (!recordName && fstatat(records,freshName.fileSystemRepresentation,&now,AT_SYMLINK_NOFOLLOW) == 0) failure = L(@"目标账号里已有同名记录，但不属于这条会话，未替换。");
        else if (recordName) { existing[@"title"] = fresh[@"title"]; existing[@"lastActivityAt"] = fresh[@"lastActivityAt"]; }
        NSData *recordBytes = recordName ? RecordData(existing) : record;
        if (!failure && !recordBytes) failure = L(@"无法生成清理副本。");
        if (!failure) {
            transcriptTemporary = [@".claude-launcher-session-" stringByAppendingString:NSUUID.UUID.UUIDString];
            recordTemporary = [@".claude-launcher-session-" stringByAppendingString:NSUUID.UUID.UUIDString];
            failure = WriteTemporary(folder,transcriptTemporary,transcript,stamp) ?: WriteTemporary(records,recordTemporary,recordBytes,0) ?: guard();
        }
    }
    if (!failure && (fstatat(folder,name.fileSystemRepresentation,&now,AT_SYMLINK_NOFOLLOW) != 0 || now.st_dev != info.st_dev || now.st_ino != info.st_ino || now.st_size != info.st_size ||
                     now.st_mtimespec.tv_sec != info.st_mtimespec.tv_sec || now.st_mtimespec.tv_nsec != info.st_mtimespec.tv_nsec)) failure = L(@"目标账号里的这条会话刚有变化，未替换。");
    // The record goes first: if it fails nothing has changed, and it differs from the old one only in title and time.
    if (!failure && (recordName ? renameat(records,recordTemporary.fileSystemRepresentation,records,recordName.fileSystemRepresentation)
                                : renameatx_np(records,recordTemporary.fileSystemRepresentation,records,freshName.fileSystemRepresentation,RENAME_EXCL)) != 0) failure = L(@"无法更新目标账号的记录，未替换。");
    if (!failure) {
        NSURL *path = [NSURL fileURLWithPath:[[[configFolder stringByAppendingPathComponent:@"projects"] stringByAppendingPathComponent:slug] stringByAppendingPathComponent:name]];
        NSURL *trashed = nil;
        if (trash) trashed = trash(path);
        else [NSFileManager.defaultManager trashItemAtURL:path resultingItemURL:&trashed error:nil];
        if (!trashed) failure = L(@"无法把旧版本移到废纸篓，未替换。");
        else if (renameatx_np(folder,transcriptTemporary.fileSystemRepresentation,folder,name.fileSystemRepresentation,RENAME_EXCL) != 0)
            failure = [NSFileManager.defaultManager moveItemAtURL:trashed toURL:path error:nil] ? L(@"无法原子发布新文件，旧版本已放回。") : L(@"新版本发布失败，旧版本还在废纸篓里，需要手动放回。");
    }
    if (transcriptTemporary) unlinkat(folder,transcriptTemporary.fileSystemRepresentation,0);
    if (recordTemporary) unlinkat(records,recordTemporary.fileSystemRepresentation,0);
    if (!failure) { fsync(folder); fsync(records); }
    if (config >= 0) close(config);
    if (projects >= 0) close(projects);
    if (folder >= 0) close(folder);
    close(records);
    return failure;
}
void SetSyncedSessionDate(NSString *configFolder, NSString *slug, NSString *session, long long stamp) {
    NSString *path = [[[[configFolder stringByAppendingPathComponent:@"projects"] stringByAppendingPathComponent:slug] stringByAppendingPathComponent:session] stringByAppendingPathExtension:@"jsonl"];
    struct timespec time = {(time_t)(stamp/1000000000LL),(long)(stamp%1000000000LL)}, times[2] = {time,time};
    utimensat(AT_FDCWD,path.fileSystemRepresentation,times,AT_SYMLINK_NOFOLLOW);
}
BOOL SyncTargetReady(NSString *profile) {
    int records = RegistrationDirectory(profile,nil);
    if (records < 0) return NO;
    close(records); return YES;
}
NSArray *SyncRecordIdentity(NSString *profile, NSString *organization) {
    int records = RegistrationDirectory(profile,organization);
    if (records < 0) return nil;
    struct stat info; char path[MAXPATHLEN];
    // A rename to another account/organization can keep the inode. Never log or persist this identity.
    NSArray *identity = fstat(records,&info) == 0 && fcntl(records,F_GETPATH,path) == 0
        ? @[@(info.st_dev),@(info.st_ino),@(info.st_birthtimespec.tv_sec),@(info.st_birthtimespec.tv_nsec),
            [NSData dataWithBytes:path length:strlen(path)]] : nil;
    close(records);
    return identity;
}
NSArray *ResolveSyncTarget(NSString *profile, NSString *(^readOrganization)(NSString **failure), NSString **organization, NSString **failure) {
    *organization = nil;
    NSArray *identity = SyncRecordIdentity(profile,nil);
    if (identity) return identity;
    int fd = ProfileDirectory(profile), root = fd >= 0 ? ChildDirectory(fd,@"claude-code-sessions") : -1; NSUInteger total = 0;
    if (fd >= 0) close(fd);
    if (root >= 0) { OrganizationDirectory(root,nil,&total); close(root); }
    // Nothing to choose between: no reason to touch the keychain.
    if (!total) { *failure = L(@"目标账号还没有可用的本地记录目录。请先在该账号正常创建一次本地会话。"); return nil; }
    if (total == 1) { *failure = L(@"目标账号的记录目录已变化或不安全，未写入。请重新同步。"); return nil; }
    NSString *why = nil, *current = readOrganization(&why);
    if (!current) {
        *failure = [NSString stringWithFormat:L(@"目标账号有多套账号／组织记录，要读到它当前的组织才能确定写入位置，但这次没有读到（%@）。如果刚才拒绝了钥匙串提示，请重新打开启动器再试。"),L(why ?: @"组织记录不可读")];
        return nil;
    }
    identity = SyncRecordIdentity(profile,current);
    if (!identity) { *failure = L(@"目标账号当前的组织还没有可用的本地记录目录。请先在该账号正常创建一次本地会话。"); return nil; }
    *organization = current;
    return identity;
}
NSInteger SyncTargetRecordFormat(NSString *profile) {
    int records = RegistrationDirectory(profile,nil);
    if (records < 0) return -1;
    BOOL known = RecordFormatKnown(records); close(records);
    return known ? 1 : 0;
}
// The sidebar ID of a published copy, read back from the target's record by cliSessionId: a replaced copy keeps the
// official record, whose sessionId need not be local_<cliSessionId>. nil when not found.
NSString *SyncedSidebarId(NSString *profile, NSString *organization, NSString *session) {
    int records = RegistrationDirectory(profile,organization);
    if (records < 0) return nil;
    NSMutableDictionary *value = nil; BOOL unsafe = NO;
    NSString *name = RecordForSession(records,session,&value,&unsafe); close(records);
    id identifier = name ? value[@"sessionId"] : nil;
    return [identifier isKindOfClass:NSString.class] ? identifier : nil;
}
// Only cliSessionId, cwd, isArchived and sessionId (the sidebar group key) leave this function; the rest of the record is dropped.
static NSDictionary *RecordFields(int directory, const char *name, BOOL *unreadable) {
    int file = openat(directory,name,O_RDONLY|O_NOFOLLOW|O_NONBLOCK|O_CLOEXEC); struct stat info;
    if (file < 0 || fstat(file,&info) != 0 || !S_ISREG(info.st_mode) || info.st_uid != getuid() || info.st_nlink != 1 || (info.st_mode & 0022) || info.st_size > 8*1024*1024) {
        if (file >= 0) close(file); *unreadable = YES; return nil;
    }
    NSMutableData *data = [NSMutableData dataWithLength:(NSUInteger)info.st_size]; NSUInteger count = 0;
    while (count < data.length) {
        ssize_t n = read(file,(char *)data.mutableBytes+count,data.length-count);
        if (n < 0 && errno == EINTR) continue;
        if (n <= 0) break;
        count += (NSUInteger)n;
    }
    close(file);
    if (count != data.length) { *unreadable = YES; return nil; }
    NSDictionary *row = [NSJSONSerialization JSONObjectWithData:data options:0 error:nil];
    if (![row isKindOfClass:NSDictionary.class] || (row[@"recordKind"] && ![row[@"recordKind"] isEqual:@"ccd"])) return nil;
    NSString *cli = row[@"cliSessionId"], *cwd = row[@"cwd"], *local = row[@"sessionId"];
    if (![cwd isKindOfClass:NSString.class] || !cwd.isAbsolutePath) return nil;
    if (!cli || cli == (id)NSNull.null) return @{@"cwd":cwd}; // A session that never started has no transcript yet.
    if (![cli isKindOfClass:NSString.class] || !UUIDString(cli)) return nil;
    NSMutableDictionary *fields = [@{@"cli":cli.lowercaseString,@"cwd":cwd,@"archived":@(row[@"isArchived"] == (id)kCFBooleanTrue)} mutableCopy];
    if ([local isKindOfClass:NSString.class]) fields[@"sessionId"] = local;
    return fields;
}
void EnumerateSessionRecords(NSString *profile, void (^record)(NSDictionary *fields, NSString *scope, BOOL unreadable), void (^problem)(NSString *text)) {
    int fd = ProfileDirectory(profile);
    if (fd < 0) { if (errno != ENOENT) problem(@"账号目录无法安全访问，整个账号跳过"); return; }
    int root = ChildDirectory(fd,@"claude-code-sessions"); int failure = errno; close(fd);
    if (root < 0) { if (failure != ENOENT) problem(@"会话记录目录无法安全打开，整个账号跳过"); return; }
    NSString *why = nil; NSArray *accounts = RegistrationChildrenWhy(root,&why); NSUInteger files = 0; BOOL limited = NO;
    if (!accounts) problem([NSString stringWithFormat:@"会话记录目录的账号层被当作不安全，整层跳过：%@",why]);
    for (NSString *account in accounts) {
        int level = ChildDirectory(root,account);
        NSArray *organizations = level >= 0 ? RegistrationChildrenWhy(level,&why) : nil;
        if (level < 0) problem(@"一个账号记录目录无法安全打开，已跳过");
        else if (!organizations) problem([NSString stringWithFormat:@"一个账号记录目录的组织层被当作不安全，整层跳过：%@",why]);
        for (NSString *organization in organizations) {
            int records = ChildDirectory(level,organization), copy = records >= 0 ? dup(records) : -1;
            DIR *stream = copy >= 0 ? fdopendir(copy) : NULL;
            if (!stream) { if (copy >= 0) close(copy); if (records >= 0) close(records); problem(@"一个组织记录目录无法安全打开，已跳过"); continue; }
            NSString *scope = [NSString stringWithFormat:@"%@/%@",account,organization];
            while (YES) {
                errno = 0; struct dirent *entry = readdir(stream);
                if (!entry) { if (errno) problem(@"读取一个组织记录目录时出错，只跳过它余下的记录"); break; }
                NSString *name = [NSString stringWithUTF8String:entry->d_name];
                if (![name hasPrefix:@"local_"] || ![name hasSuffix:@".json"]) continue;
                if (++files > 20000) { limited = YES; break; }
                BOOL unreadable = NO; NSDictionary *fields = RecordFields(records,entry->d_name,&unreadable);
                record(fields,scope,unreadable);
            }
            closedir(stream); close(records);
            if (limited) break;
        }
        if (level >= 0) close(level);
        if (limited) { problem(@"会话记录超过 20000 条，后面的没有读取"); break; }
    }
    close(root);
}

void TestProjectImport(void) {
    NSFileManager *fm = NSFileManager.defaultManager;
    NSString *root = [fm.currentDirectoryPath stringByAppendingPathComponent:[@".claude-import-tests-" stringByAppendingString:NSUUID.UUID.UUIDString]];
    NSString *home = [root stringByAppendingPathComponent:@"home"], *support = [home stringByAppendingPathComponent:@"Library/Application Support"];
    NSMutableArray *profiles = [NSMutableArray array];
    for (NSInteger n = 1; n <= 10; n++) [profiles addObject:[support stringByAppendingPathComponent:n == 1 ? @"Claude" : n == 2 ? @"Claude-Second" : [NSString stringWithFormat:@"Claude-Profile-%02ld",(long)n]]];
    NSString *project = [root stringByAppendingPathComponent:@"项目-quoted\"-folder"], *second = [root stringByAppendingPathComponent:@"Second"];
    NSString *storePath = [support stringByAppendingPathComponent:@"Claude Launcher"];
    void (^mkdir)(NSString *) = ^(NSString *path) { NSCAssert([fm createDirectoryAtPath:path withIntermediateDirectories:YES attributes:nil error:nil],@"mkdir synthetic"); };
    mkdir(project); mkdir(second); mkdir(profiles[2]);
    ProjectStore *store = [[ProjectStore alloc] initWithDirectory:storePath home:home applicationPaths:@[]]; [store load];
    NSString *session = [@"local_" stringByAppendingString:NSUUID.UUID.UUIDString];
    NSString *(^quoted)(NSString *) = ^NSString *(NSString *value) {
        return [[NSString alloc] initWithData:[NSJSONSerialization dataWithJSONObject:value options:NSJSONWritingFragmentsAllowed error:nil] encoding:NSUTF8StringEncoding];
    };
    NSString *(^prefix)(NSString *) = ^NSString *(NSString *path) {
        return [NSString stringWithFormat:@"{\"sessionId\":%@,\"cliSessionId\":%@,\"cwd\":%@,\"originCwd\":%@,",quoted(session),quoted(NSUUID.UUID.UUIDString),quoted(second),quoted(path)];
    };
    NSMutableArray *sources = [NSMutableArray array];
    for (NSInteger i = 0; i < 2; i++) {
        NSString *directory = [profiles[i] stringByAppendingPathComponent:[NSString stringWithFormat:@"claude-code-sessions/%@/%@",NSUUID.UUID.UUIDString,NSUUID.UUID.UUIDString]];
        mkdir(directory); NSString *file = [directory stringByAppendingPathComponent:[session stringByAppendingString:@".json"]];
        NSString *header = prefix(project);
        if (i == 1) header = [@"{\"recordKind\":\"ccd\"," stringByAppendingString:[header substringFromIndex:1]];
        NSString *body = [header stringByAppendingString:@"\"prompt\":\"SYNTHETIC MUST NOT BE READ\",\"isArchived\":true}"];
        NSCAssert([body writeToFile:file atomically:NO encoding:NSUTF8StringEncoding error:nil],@"write fixture");
        [sources addObject:file];
        int fd = open(file.fileSystemRepresentation,O_RDONLY);
        NSCAssert([ReadPathPrefix(fd,session) isEqual:project],@"prefer origin; Unicode and escaped path");
        NSCAssert(lseek(fd,0,SEEK_CUR) == (off_t)[header lengthOfBytesUsingEncoding:NSUTF8StringEncoding],@"no single byte of following field is read"); close(fd);
    }
    NSDictionary *found = DiscoverProjects(profiles,store,home);
    NSArray *candidates = found[@"candidates"];
    NSCAssert(([found[@"created"] integerValue] == 3 && candidates.count == 1 && [candidates[0][@"accounts"] isEqual:@[@1,@2]]),@"all created accounts, no running process required, cross-account dedup");
    NSCAssert([found[@"summaries"] count] == 3,@"missing index reported separately");
    // A writer can keep its exclusive advisory lock, write and replace a record during prefix discovery.
    NSString *source = sources.firstObject;
    int writer = open(source.fileSystemRepresentation,O_WRONLY|O_EXLOCK|O_NONBLOCK);
    NSCAssert(writer >= 0 && [DiscoverProjects(@[profiles[0]],store,home)[@"candidates"] count] == 1,@"discovery takes no lock");
    int reader = open(source.fileSystemRepresentation,O_RDONLY|O_NONBLOCK);
    int parent = ProfileDirectory(source.stringByDeletingLastPathComponent);
    struct stat before;
    NSCAssert(reader >= 0 && parent >= 0 && fstat(reader,&before) == 0,@"simultaneous read");
    NSCAssert(pwrite(writer," ",1,before.st_size) == 1 && !SameImportSource(parent,source.lastPathComponent,before),@"in-place write detected");
    NSCAssert(fstat(reader,&before) == 0 && SameImportSource(parent,source.lastPathComponent,before),@"stable record");
    NSCAssert([[prefix(project) stringByAppendingString:@"\"end\":true}"] writeToFile:source atomically:YES encoding:NSUTF8StringEncoding error:nil] &&
              [ReadPathPrefix(reader,session) isEqual:project] && !SameImportSource(parent,source.lastPathComponent,before),@"replaced prefix discarded");
    close(reader); close(parent); close(writer);
    puts("PASS: M7 project import permits concurrent writes and atomic replacement, discards stale records");
    NSString *why = nil; NSUInteger skipped = 0;
    NSArray *rows = PrepareProjectImport(store,@[project,project,home,@"/",profiles[0],@"relative"],home,&skipped);
    NSCAssert(rows.count == 1 && skipped == 5 && [rows[0][@"lastAccount"] integerValue] == 0,@"path guards and no account binding");
    NSCAssert(![fm fileExistsAtPath:[storePath stringByAppendingPathComponent:@"projects.json"]],@"discovery/prepare/cancel do not save");
    NSMutableDictionary *custom = [rows[0] mutableCopy]; custom[@"name"] = @"Custom"; custom[@"group"] = @"Keep"; custom[@"lastAccount"] = @7;
    NSCAssert([store save:@[custom] error:&why],@"seed list");
    rows = PrepareProjectImport(store,@[project,second],home,&skipped);
    NSCAssert(rows.count == 2 && skipped == 1 && [rows[0] isEqual:custom],@"preserve name/group/order/last account");
    NSCAssert([store save:rows error:&why],@"atomic batch save"); [store load];
    NSCAssert(store.projects.count == 2 && [PrepareProjectImport(store,@[project,second],home,NULL) isEqual:store.projects],@"round trip idempotent");
    NSCAssert([store save:@[] error:&why] && [fm fileExistsAtPath:project],@"remove imported record leaves files");
    NSString *file = sources[0];
    // Unknown fields must stop before their values; a compatibility change never enables a broader reader.
    NSString *lead = [NSString stringWithFormat:@"{\"sessionId\":%@,\"prompt\"",quoted(session)];
    NSCAssert([[lead stringByAppendingString:@":\"PRIVATE SYNTHETIC TEXT\"}"] writeToFile:file atomically:NO encoding:NSUTF8StringEncoding error:nil],@"unknown field fixture");
    int fd = open(file.fileSystemRepresentation,O_RDONLY);
    NSCAssert(!ReadPathPrefix(fd,session) && lseek(fd,0,SEEK_CUR) == (off_t)[lead lengthOfBytesUsingEncoding:NSUTF8StringEncoding],@"unknown value never read"); close(fd);
    NSArray *invalid = @[@"{}",@"{\"sessionId\":null}",@"{\"sessionId\":\"wrong\"}",[@"{\"sessionId\":\"" stringByPaddingToLength:40000 withString:@"x" startingAtIndex:0]];
    for (NSString *text in invalid) {
        NSCAssert([text writeToFile:file atomically:NO encoding:NSUTF8StringEncoding error:nil],@"invalid fixture"); fd = open(file.fileSystemRepresentation,O_RDONLY);
        NSCAssert(!ReadPathPrefix(fd,session) && lseek(fd,0,SEEK_CUR) <= 32768,@"invalid/bounded header"); close(fd);
    }
    NSCAssert([fm removeItemAtPath:file error:nil] && [fm createSymbolicLinkAtPath:file withDestinationPath:sources[1] error:nil],@"symlink source");
    found = DiscoverProjects(profiles,store,home);
    NSCAssert([found[@"candidates"][0][@"accounts"] isEqual:@[@2]],@"linked source not read");
    NSCAssert([fm removeItemAtPath:file error:nil] && link([sources[1] fileSystemRepresentation],file.fileSystemRepresentation) == 0,@"hardlink source");
    NSCAssert([DiscoverProjects(profiles,store,home)[@"candidates"] count] == 0,@"both multiply linked sources refused");
    NSCAssert([fm removeItemAtPath:file error:nil],@"restore link count");
    NSString *alias = [root stringByAppendingPathComponent:@"alias"];
    NSCAssert([fm createSymbolicLinkAtPath:alias withDestinationPath:profiles[1] error:nil],@"profile alias");
    NSCAssert([DiscoverProjects(@[alias],store,home)[@"candidates"] count] == 0,@"profile symlink refused");
    NSString *gone = [root stringByAppendingPathComponent:@"Gone"]; mkdir(gone); NSCAssert([fm removeItemAtPath:gone error:nil],@"delete synthetic candidate");
    NSCAssert(PrepareProjectImport(store,@[gone],home,&skipped).count == 0 && skipped == 1,@"revalidate disappeared path at commit");
    NSCAssert(ProjectNeedsManualImport(@"/private/tmp/test",home) && ProjectNeedsManualImport(home,home),@"broad and transient directories require manual flow");
    int directory = ProfileDirectory([sources[1] stringByDeletingLastPathComponent]);
    ScanCounts capped = {.entries=20000}; NSMutableDictionary *none = [NSMutableDictionary dictionary];
    ScanLevel(directory,2,2,store,home,none,&capped); close(directory);
    NSCAssert(capped.limited && capped.records == 0 && !none.count,@"enumeration cap reports incomplete without reading records");
    NSString *normalHeader = [NSString stringWithFormat:@"{\"sessionId\":%@,\"cwd\":%@,\"originCwd\":\"\",",quoted(session),quoted(second)];
    NSCAssert([[normalHeader stringByAppendingString:@"\"prompt\":\"PRIVATE SYNTHETIC TEXT\"}"] writeToFile:file atomically:NO encoding:NSUTF8StringEncoding error:nil],@"optional CLI id fixture");
    fd = open(file.fileSystemRepresentation,O_RDONLY);
    NSCAssert([ReadPathPrefix(fd,session) isEqual:second] && lseek(fd,0,SEEK_CUR) == (off_t)[normalHeader lengthOfBytesUsingEncoding:NSUTF8StringEncoding],@"missing cli id and empty origin supported without suffix read"); close(fd);
    NSCAssert(chmod(file.fileSystemRepresentation,0666) == 0,@"synthetic writable source");
    found = DiscoverProjects(profiles,store,home);
    NSCAssert([found[@"candidates"] count] == 1 && [found[@"candidates"][0][@"accounts"] isEqual:@[@2]],@"other-writable record refused");
    NSCAssert(chmod(file.fileSystemRepresentation,0600) == 0,@"restore synthetic permission");
    NSCAssert([fm removeItemAtPath:root error:nil],@"clean import fixtures");
    puts("PASS: project import prefixes stop before bodies, unknown fields refused, all created/offline accounts, dedup, revalidation, cancel/no-write, batch round trip, links and non-destructive removal; synthetic fixtures only");
}
