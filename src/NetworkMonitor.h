#import <Cocoa/Cocoa.h>

void TestNetworkRecordingInputs(void);

@interface NetworkMonitor : NSWindowController <NSWindowDelegate>
- (instancetype)initWithInstances:(NSArray<NSDictionary *> *(^)(void))instances
                          onEvent:(void (^)(NSInteger, NSString *, BOOL))onEvent preferences:(NSUserDefaults *)preferences;
@property (readonly) BOOL recording;
@property (readonly) BOOL canPauseRecording;
@property (readonly) NSString *recordingStatus;
- (void)pauseRecording;
- (NSDictionary *)beginLaunch:(NSInteger)account entry:(NSString *)entry;
- (BOOL)acceptsLaunch:(NSDictionary *)attempt;
- (void)recordLaunch:(NSDictionary *)attempt stage:(NSString *)stage identity:(NSDictionary *)identity;
- (void)setAutomaticRecording:(BOOL)on;
- (void)instanceInventoryChanged;
- (void)finish;
@end
