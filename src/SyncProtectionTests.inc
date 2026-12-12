// Stop before any profile, organization, session or keychain access. Exercise both real selection paths and the post-preview check.
@interface SyncProtectionFixture : Launcher
@property NSDictionary *sample;
@property NSUInteger resolutions, confirmations, refusals;
@property BOOL invalidate, dismissed;
@end
@implementation SyncProtectionFixture
- (NSDictionary *)scanProcesses:(NSString **)failure {
    if (self.dismissed) self.inventoryGeneration++;
    if (!self.sample) *failure = @"incomplete";
    return self.sample;
}
- (void)refreshProjects:(id)sender {}
- (void)alert:(NSString *)title detail:(NSString *)detail { self.refusals++; }
- (void)resolveSelectedSessions:(NSArray *)selected to:(NSInteger)to generation:(NSUInteger)generation {
    self.resolutions++;
    NSCAssert(to == 2 && self.syncingSessions && [self.checking containsObject:@2],@"reserve the selected target before resolving");
    [self writeSessionSync:selected failures:@[] to:to organization:nil generation:generation guard:^NSString *{ return @"fixture"; }];
}
- (BOOL)confirmSessionSync:(NSArray *)cleans failures:(NSArray *)failures to:(NSInteger)to {
    self.confirmations++;
    if (self.invalidate) self.inventoryGeneration++; // A scan failed or the target started and exited again.
    else self.sample = @{@2:@{@300:@42}};
    return YES;
}
- (void)beginSyncProgress:(NSString *)title total:(NSUInteger)total {
    NSCAssert(NO,@"a target that started after preview may not enter the writer");
}
@end

static void TestSyncProtection(void) {
    for (NSNumber *recent in @[@NO,@YES]) {
        SyncProtectionFixture *fixture = [SyncProtectionFixture new];
        fixture.preferences = FixtureDefaults(NSUUID.UUID.UUIDString);
        fixture.recentSessions = @[@{@"account":@3}]; fixture.recentAccounts = @[@2,@3];
        NSMenuItem *item = [[NSMenuItem alloc] initWithTitle:@"fixture" action:NULL keyEquivalent:@""];
        item.tag = 2; item.representedObject = fixture.recentSessions[0]; item.enabled = YES;
        void (^selectTarget)(void) = ^{
            if (recent.boolValue) [fixture recentSyncTo:item];
            else [fixture previewSessionSync:fixture.recentSessions to:2];
            NSCAssert(!fixture.syncingSessions && !fixture.checking.count,@"release target on rejection");
        };
        fixture.inventory = fixture.sample = @{@2:@{@300:@42}}; selectTarget();
        fixture.inventory = @{};
        fixture.sample = nil; selectTarget();
        fixture.sample = @{}; fixture.loginPending = YES; selectTarget(); fixture.loginPending = NO;
        fixture.loginAccount = 3; selectTarget(); fixture.loginAccount = 0;
        fixture.starting[@2] = NSDate.date; selectTarget(); [fixture.starting removeAllObjects];
        fixture.pendingLaunches[@2] = [ManualRequest new]; selectTarget(); [fixture.pendingLaunches removeAllObjects];
        fixture.dismissed = YES; selectTarget(); fixture.dismissed = NO;
        NSCAssert(fixture.refusals == 5 && !fixture.resolutions,@"busy, protected, running and unknown targets never enter organization resolution");
        selectTarget();
        fixture.sample = @{}; fixture.invalidate = YES; selectTarget();
        NSCAssert(fixture.resolutions == 2 && fixture.confirmations == 2,@"both post-preview changes reached confirmation and blocked writing");
    }
    puts("PASS: M8 project and recent sync reject busy or running targets before resolution and recheck before writing");
}
