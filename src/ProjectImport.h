#import "Projects.h"

// Read only the known path prefix of desktop records; never deserialize whole sessions.
NSDictionary *DiscoverProjects(NSArray<NSString *> *profiles, ProjectStore *validator, NSString *home);
BOOL ProjectNeedsManualImport(NSString *path, NSString *home);
// Returns appended records without saving; revalidates every selected path.
NSArray *PrepareProjectImport(ProjectStore *store, NSArray<NSString *> *paths, NSString *home, NSUInteger *skipped);
void TestProjectImport(void);

// Publishes a cleaned session: transcript first, then the record that points at it. Never overwrites; a failed
// record removes only the transcript created here. guard is checked before each publication. The transcript carries stamp
// (nanoseconds; 0 keeps the write time) before it appears. Returns nil on success.
BOOL SessionRecordFormatKnown(NSString *directory);
NSString *PublishSyncedSession(NSString *profile, NSString *organization, NSString *configFolder, NSString *slug, NSString *session,
    NSData *transcript, NSData *record, long long stamp, NSString *(^guard)(void));
// Replaces a linked session's transcript with a newer version. The old transcript goes through trash (nil: the Trash) and is put
// back if the new one cannot be published. The target's own record keeps its fields; only title and lastActivityAt change, or
// record is added when it has none. Refused when the target's file is newer than stamp (nanoseconds), differs from expected {stamp, size}
// (what the list showed; nil skips this) or changes meanwhile. The new transcript carries stamp before it appears. Returns nil on success.
NSString *ReplaceSyncedSession(NSString *profile, NSString *organization, NSString *configFolder, NSString *slug, NSString *session,
    NSData *transcript, NSData *record, long long stamp, NSDictionary *expected, NSURL *(^trash)(NSURL *path), NSString *(^guard)(void));
// Sets a transcript's modification time. Writes already carry the source's time; self-tests use this for fixtures.
void SetSyncedSessionDate(NSString *configFolder, NSString *slug, NSString *session, long long stamp);
// True once the account has its one account/organization folder; a session cannot be published before that.
BOOL SyncTargetReady(NSString *profile);
// Decides where a sync may write. With one folder, organization stays nil and readOrganization is not called (it may touch the
// keychain). With several, the folder must match the target's current organization. Keep the returned identity only for this preview.
NSArray *ResolveSyncTarget(NSString *profile, NSString *(^readOrganization)(NSString **failure), NSString **organization, NSString **failure);
// Reopen without accessing the keychain. Both the directory and its position under the target must still match.
NSArray *SyncRecordIdentity(NSString *profile, NSString *organization);
// 1 known, 0 unknown record format, -1 no single account/organization folder yet.
NSInteger SyncTargetRecordFormat(NSString *profile);
// A published copy's sidebar ID (its record's sessionId), looked up by cliSessionId; nil when not found.
NSString *SyncedSidebarId(NSString *profile, NSString *organization, NSString *session);
// Every local_*.json under the profile's account/organization folders. fields is nil when the record cannot be read (unreadable)
// or is malformed; {cwd} alone for a session that never started; otherwise {cli, cwd, archived, sessionId?}. scope is "<account folder>/<organization folder>". An unsafe level
// or a folder that fails is skipped alone and reported through problem.
void EnumerateSessionRecords(NSString *profile, void (^record)(NSDictionary *fields, NSString *scope, BOOL unreadable), void (^problem)(NSString *text));
