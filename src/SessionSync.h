#import <Foundation/Foundation.h>

// One-way cleaned copy of a local Code session for another account. Everything is rebuilt from a whitelist;
// nothing here starts Claude, sends a request, or reads credentials.

// Claude Code's project folder name for a working directory; nil if it would need Claude's hashed long form.
NSString *SessionProjectSlug(NSString *cwd);
// Every non-empty session file in one project's folder, newest first: {path, id, title, modified, stamp (nanoseconds)}. Reads only each
// file's tail. The sync list no longer uses it (records decide, see SessionSyncRows); diagnostics counts these files.
NSArray<NSDictionary *> *SessionSyncList(NSString *configFolder, NSString *project);
// What a listing skipped and why, for diagnostics. IDs and working directories only, never titles or text.
@interface SessionSyncScan : NSObject
@property NSMutableArray<NSString *> *problems;
@property NSUInteger records, unreadable, invalid, unstarted;   // unstarted: records without cliSessionId (no conversation yet)
@property NSMutableDictionary<NSString *,NSString *> *active;   // cliSessionId -> cwd, unarchived
@property NSMutableArray<NSArray<NSString *> *> *archived;       // [cliSessionId, cwd]
@property NSMutableArray<NSDictionary *> *skipped;              // {id, cwd, reason: outside|slug|missing|link|empty, project?}
@property BOOL noProjectsFolder;
@end
// The sync list follows the source's official records (SPEC 同步会话): only unarchived records, whose transcript is
// projects/<cwd folder>/<cliSessionId>.jsonl, each under the deepest listed project holding its cwd (worktrees included).
// projects: [{path, name, ...}]. Rows, newest first: {path, id, title, modified, stamp, size, project, group?, groupRank?}. scan may be nil.
NSArray<NSDictionary *> *SessionSyncRows(NSString *configFolder, NSString *profile, NSArray<NSDictionary *> *projects, SessionSyncScan *scan);
// The deepest project holding cwd (real paths, so links and worktrees count); nil when outside all of them.
NSDictionary *SessionProjectFor(NSString *cwd, NSArray<NSDictionary *> *projects);
// Source sidebar groups (read only) of one record scope in <profile>/claude_desktop_config.json:
// {byKey: {"code:<record sessionId>": group name}, order: [names in sidebar order]}. Empty when unreadable.
NSDictionary *SidebarGroupsRead(NSString *profile, NSString *scope);
// Grouping instruction for the target's own Claude: fixed text plus {"groups":[{"name","sessions":[sidebar IDs]}]}.
// pairs: [group name, sidebar ID]; groups keep first-seen order, IDs are deduplicated, invalid ones dropped. nil when none is left.
NSString *SidebarGroupInstruction(NSArray<NSArray<NSString *> *> *pairs);
// claude://code/new?q=…&folder=…, which only fills in a new Code session; nil when the prompt is too long, empty or starts with /.
NSString *SidebarNewSessionLink(NSString *prompt, NSString *folder);
// Only links in the form SidebarNewSessionLink makes: escaped, printable ASCII, no quotes or spaces.
BOOL SidebarLinkValid(NSString *link);
// Remove an exact legacy 【group】 prefix only from a sync copy whose remaining base title is nonblank; keep the suffix.
NSString *SessionTitleWithoutGroup(NSString *title, NSString *group);
// Whether a title carries the suffix of an earlier sync.
BOOL SessionIsSyncCopy(NSString *title);
// On failure: {error}. On success: {sessionId, slug, cwd, title, jsonl, record, preview, report, messages, bytes, stamp, sourceSize}.
// stamp and sourceSize are the source snapshot that was cleaned.
// sessionId is targetId when replacing a linked copy, otherwise new. group permits legacy prefix removal; nil preserves it.
NSDictionary *CleanSession(NSString *sourcePath, NSString *project, NSString *home, NSString *targetId, NSString *group);
// One row per session, keeping the newest of each linked group and adding revision, versions {account: {id, stamp, size, revision,
// group?}}, linked, and conflict when two endpoints changed since their last sync at the same time. Newest: later modification time,
// then higher sync revision. baselines (SessionSyncBaselines) give each endpoint's size and time at its last sync; nil for none.
NSArray<NSDictionary *> *MergeLinkedSessions(NSArray<NSDictionary *> *sessions, NSArray<NSDictionary *> *links, NSDictionary *baselines);
// Validated launcher preference {"account:id": {stamp, size, revision}}: {} when absent, nil when unrecognized (then it is not rewritten).
NSDictionary *SessionSyncBaselines(id stored);
// After one successful write: source and target as they stand now, under one revision (kept when this source snapshot was synced before).
void SessionSyncRecordBaseline(NSMutableDictionary *baselines, NSDictionary *clean, NSInteger to);
// Title migration only: source group, or the sole known linked group when ungrouped. Never changes sidebar grouping.
// plainTitles holds account:id keys of copies written without adding prefixes; their user-supplied titles are preserved.
NSString *SessionLegacyTitleGroup(NSDictionary *row, NSArray<NSString *> *plainTitles);
// What one account holds of a merged row: 0 nothing, 1 an older version, 2 the newest, 3 conflicting changes (no newest can be told).
NSInteger SessionVersionAt(NSDictionary *row, NSInteger account);
// Links are groups {account: session id} of the same conversation; returns them with this pair joined.
NSArray<NSDictionary *> *LinkSessions(NSArray<NSDictionary *> *links, NSInteger from, NSString *fromId, NSInteger to, NSString *toId);
void TestSessionSync(void);
