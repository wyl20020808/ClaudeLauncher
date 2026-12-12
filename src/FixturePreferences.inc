// NSUserDefaults uses cfprefsd even when a test overrides HOME. Keep test preferences in the fixture.
@interface FixturePreferences : NSObject
@property NSString *file;
@property BOOL failWrites;
@end
@implementation FixturePreferences
- (NSDictionary *)contents { return [NSDictionary dictionaryWithContentsOfFile:self.file] ?: @{}; }
- (id)objectForKey:(NSString *)key { return self.contents[key]; }
- (NSArray *)arrayForKey:(NSString *)key { return [self objectForKey:key]; }
- (NSDictionary *)dictionaryForKey:(NSString *)key { return [self objectForKey:key]; }
- (BOOL)boolForKey:(NSString *)key { return [[self objectForKey:key] boolValue]; }
- (NSInteger)integerForKey:(NSString *)key { return [[self objectForKey:key] integerValue]; }
- (void)setObject:(id)value forKey:(NSString *)key {
    if (self.failWrites) return;
    NSMutableDictionary *next = self.contents.mutableCopy;
    next[key] = value;
    NSCAssert([next writeToFile:self.file atomically:YES],@"write isolated preferences");
}
- (void)removeObjectForKey:(NSString *)key { [self setObject:nil forKey:key]; }
- (void)setInteger:(NSInteger)value forKey:(NSString *)key { [self setObject:@(value) forKey:key]; }
- (void)setBool:(BOOL)value forKey:(NSString *)key { [self setObject:@(value) forKey:key]; }
- (BOOL)synchronize { return !self.failWrites; }
@end
static NSUserDefaults *FixtureDefaults(NSString *suite) {
    FixturePreferences *preferences = [FixturePreferences new];
    preferences.file = [FixtureRoot stringByAppendingPathComponent:[@"Library/Preferences" stringByAppendingPathComponent:suite]];
    return (id)preferences;
}
