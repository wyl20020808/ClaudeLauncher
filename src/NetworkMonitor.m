#import "NetworkMonitor.h"
#import "Localization.h"
#import <UniformTypeIdentifiers/UniformTypeIdentifiers.h>
#import <libproc.h>
#import <unistd.h>
#import <fcntl.h>

@interface NetworkMonitor () <NSTextFieldDelegate>
@property (copy) NSArray<NSDictionary *> *(^instances)(void);
@property (copy) void (^onEvent)(NSInteger,NSString *,BOOL);
@property (strong) NSTask *worker;
@property (strong) NSFileHandle *input, *output;
@property (strong) NSMutableData *pending;
@property (strong) NSTimer *timer;
@property (strong) NSTextField *source, *ingress, *nodes, *state;
@property (strong) NSTextField *clockLabel;
@property (strong) NSUserDefaults *preferences;
@property (copy) NSArray<NSNumber *> *elapsed;
@property long long monitorMs;
@property long long lastValidMs;
@property (strong) NSTextField *trace, *iface, *gateway;
@property (strong) NSStackView *evidence;
@property (strong) NSTextView *viewText;
@property (strong) NSPopUpButton *account, *hours, *runPicker;
@property (strong) NSButton *startButton, *stopButton, *markButton, *saveButton;
@property (strong) NSButton *chooseLog;
@property (strong) NSSegmentedControl *section;
@property (strong) NSMutableString *liveText;
@property (copy) NSString *report;
@property (copy) NSString *reportLog;
@property NSInteger reportRequest;
@property (readwrite) BOOL recording;
@property BOOL automatic, starting, stopping, restartAfterStop;
@property (copy) NSString *recordingSession;
@property (copy) NSArray *powerObservers;
@end

static NSArray *ObserveRecordingPower(NSNotificationCenter *center, void (^event)(NSString *, long long)) {
    NSMutableArray *tokens=[NSMutableArray array];
    for (NSNotificationName name in @[NSWorkspaceWillSleepNotification,NSWorkspaceDidWakeNotification]) {
        NSString *stage=[name isEqual:NSWorkspaceWillSleepNotification] ? @"suspend" : @"resume";
        id token=[center addObserverForName:name object:nil queue:nil usingBlock:^(NSNotification *note) {
            long long when=(long long)(NSDate.date.timeIntervalSince1970*1000);
            if (NSThread.isMainThread) event(stage,when);
            else dispatch_async(dispatch_get_main_queue(),^{event(stage,when);});
        }];
        [tokens addObject:token];
    }
    return tokens;
}
static NSDictionary *RecordingRootsCommand(NSArray *roots) {
    return @{@"op":@"roots", @"asOfMs":@((long long)(NSDate.date.timeIntervalSince1970*1000)),
             @"healthy":roots ? @YES : @NO, @"roots":roots ?: @[]};
}

void TestNetworkRecordingInputs(void) {
    // The Go reader requires a JSON boolean. A nil inventory is a sampling gap;
    // a successful scan with no running instances still counts as a valid sample.
    for (id sample in @[NSNull.null, @[], @[@{@"pid":@42}]]) {
        NSArray *roots=sample==NSNull.null ? nil : sample;
        NSData *wire=[NSJSONSerialization dataWithJSONObject:RecordingRootsCommand(roots) options:0 error:nil];
        NSDictionary *message=[NSJSONSerialization JSONObjectWithData:wire options:0 error:nil];
        NSNumber *healthy=message[@"healthy"];
        NSCAssert(healthy && CFGetTypeID((__bridge CFTypeRef)healthy)==CFBooleanGetTypeID() &&
                  healthy.boolValue==(roots!=nil) &&
                  [message[@"roots"] isEqual:(roots ?: @[])], @"typed roots message on the observer pipe");
    }
    // Synthetic notifications stay in this private center. No real sleep, wake or worker.
    NSNotificationCenter *center=[NSNotificationCenter new];
    NSMutableArray *stages=[NSMutableArray array];
    NSArray *tokens=ObserveRecordingPower(center,^(NSString *stage,long long when) {
        NSCAssert(when>0,@"power notification timestamp");[stages addObject:stage];
    });
    [center postNotificationName:NSWorkspaceWillSleepNotification object:nil];
    [center postNotificationName:@"unrelated" object:nil];
    [center postNotificationName:NSWorkspaceDidWakeNotification object:nil];
    for (id token in tokens) [center removeObserver:token];
    [center postNotificationName:NSWorkspaceDidWakeNotification object:nil];
    NSCAssert([stages isEqual:(@[@"suspend",@"resume"])],@"short sleep/wake pair only while subscribed");
    // Use the real message encoder with an isolated pipe. No worker, system sampling or account files.
    NetworkMonitor *monitor = [[NetworkMonitor alloc] initWithWindow:nil];
    NSPipe *pipe = [NSPipe pipe];
    monitor.input = pipe.fileHandleForWriting;
    NSCAssert(![monitor beginLaunch:2 entry:@"window"],@"recording is opt-in");
    monitor.recordingSession = @"first";
    monitor.recording = YES;
    NSDictionary *attempt = [monitor beginLaunch:2 entry:@"window"];
    [monitor recordLaunch:attempt stage:@"request" identity:nil];
    [monitor recordLaunch:attempt stage:@"returned_instance" identity:@{@"pid":@42,@"born":@123,@"image":@"private-fixture"}];
    monitor.recordingSession = @"second";
    [monitor recordLaunch:attempt stage:@"expired" identity:nil];
    monitor.recording = NO;
    [monitor.input closeFile];
    NSData *bytes = [pipe.fileHandleForReading readDataToEndOfFile];
    NSString *messages = [[NSString alloc] initWithData:bytes encoding:NSUTF8StringEncoding];
    NSArray *rows = [messages componentsSeparatedByString:@"\n"];
    NSCAssert(rows.count == 4 && ![messages containsString:@"private-fixture"] && ![messages containsString:@"expired"],@"only three sanitized events for this recording");
    for (NSUInteger i=0;i<3;i++) {
        NSDictionary *item = [NSJSONSerialization JSONObjectWithData:[rows[i] dataUsingEncoding:NSUTF8StringEncoding] options:0 error:nil];
        NSCAssert([item[@"attempt"] isEqual:attempt[@"attempt"]] && [item[@"account"] isEqual:@2] &&
            [item[@"stage"] isEqual:(@[@"click",@"request",@"returned_instance"][i])],@"one attempt, ordered events");
    }
    puts("PASS: M8 isolated recording pipe ignores late receipts from a previous session and excludes paths");
}
@implementation NetworkMonitor
- (instancetype)initWithInstances:(NSArray<NSDictionary *> *(^)(void))instances onEvent:(void (^)(NSInteger,NSString *,BOOL))onEvent preferences:(NSUserDefaults *)preferences {
    NSWindow *win=[[NSWindow alloc] initWithContentRect:NSMakeRect(0,0,760,620)
        styleMask:NSWindowStyleMaskTitled|NSWindowStyleMaskClosable|NSWindowStyleMaskMiniaturizable|NSWindowStyleMaskResizable
        backing:NSBackingStoreBuffered defer:NO];
    if (!(self=[super initWithWindow:win])) return nil;
    self.instances=instances; self.onEvent=onEvent; self.preferences=preferences; self.liveText=[NSMutableString string];
    win.title=[@"Claude Master · " stringByAppendingString:L(@"网络记录")]; win.minSize=NSMakeSize(650,550); win.delegate=self; win.releasedWhenClosed=NO;
    NSStackView *stack=[NSStackView new]; stack.orientation=NSUserInterfaceLayoutOrientationVertical;
    stack.alignment=NSLayoutAttributeLeading; stack.spacing=8; stack.translatesAutoresizingMaskIntoConstraints=NO;
    NSView *content=win.contentView; [content addSubview:stack];
    [NSLayoutConstraint activateConstraints:@[[stack.leadingAnchor constraintEqualToAnchor:content.leadingAnchor constant:18],
        [stack.trailingAnchor constraintEqualToAnchor:content.trailingAnchor constant:-18],[stack.topAnchor constraintEqualToAnchor:content.topAnchor constant:16],
        [stack.bottomAnchor constraintEqualToAnchor:content.bottomAnchor constant:-16]]];
    self.source=[self field:@"本地代理日志（可选，Mihomo）" stack:stack];
    self.source.delegate=self;
    self.ingress=[self field:@"指定显式入口（可选，如 127.0.0.1:7890，TUN 留空）" stack:stack];
    self.nodes=[self field:@"美国代理清单（US=节点名，可选 US-IP=已核实的出口IP，多项用分号分隔）" stack:stack];
    self.nodes.delegate=self;
    NSButton *details=[NSButton checkboxWithTitle:L(@"已有网卡或末跳记录（可选）") target:self action:@selector(toggleEvidence:)];
    [stack addArrangedSubview:details]; self.evidence=[NSStackView new]; self.evidence.orientation=NSUserInterfaceLayoutOrientationVertical;
    self.evidence.alignment=NSLayoutAttributeLeading; [stack addArrangedSubview:self.evidence];
    [self.evidence.widthAnchor constraintEqualToAnchor:stack.widthAnchor].active=YES;
    self.trace=[self field:@"正在追加的本机 pcapng 路径" stack:self.evidence]; self.iface=[self field:@"记录中的出接口名称" stack:self.evidence];
    self.gateway=[self field:@"末跳网关的本机 conntrack 日志路径" stack:self.evidence];
    self.evidence.hidden=YES;
    self.startButton=[self button:@"开始记录" action:@selector(start:)];
    self.stopButton=[self button:@"停止记录" action:@selector(stop:)];
    self.chooseLog=[self button:@"选择 Clash 日志…" action:@selector(pickLog:)];
    [stack addArrangedSubview:[NSStackView stackViewWithViews:@[self.startButton,self.stopButton,self.chooseLog]]];
    self.state=[NSTextField wrappingLabelWithString:@""]; [stack addArrangedSubview:self.state];
    self.clockLabel=[NSTextField labelWithString:@""]; [stack addArrangedSubview:self.clockLabel];
    [self.state.widthAnchor constraintEqualToAnchor:stack.widthAnchor].active=YES;
    self.section=[NSSegmentedControl segmentedControlWithLabels:@[L(@"实时记录"),L(@"报告预览")]
        trackingMode:NSSegmentSwitchTrackingSelectOne target:self action:@selector(showSection:)];
    self.section.selectedSegment=0;
    self.runPicker=[NSPopUpButton new];self.runPicker.target=self;self.runPicker.action=@selector(jumpToRun:);
    self.runPicker.accessibilityLabel=L(@"定位运行"); [self resetRunPicker];
    [self.runPicker.widthAnchor constraintEqualToConstant:310].active=YES;
    ((NSPopUpButtonCell *)self.runPicker.cell).lineBreakMode=NSLineBreakByTruncatingTail;
    [stack addArrangedSubview:[NSStackView stackViewWithViews:@[self.section,self.runPicker]]];
    NSScrollView *scroll=[NSTextView scrollableTextView]; self.viewText=scroll.documentView;
    self.viewText.editable=NO; self.viewText.richText=NO; self.viewText.font=[NSFont systemFontOfSize:13];
    self.viewText.textContainerInset=NSMakeSize(8,8); self.viewText.accessibilityLabel=L(@"网络记录");
    [stack addArrangedSubview:scroll]; [scroll.widthAnchor constraintEqualToAnchor:stack.widthAnchor].active=YES;
    [scroll.heightAnchor constraintGreaterThanOrEqualToConstant:110].active=YES;
    self.account=[NSPopUpButton new]; [self.account addItemWithTitle:L(@"全部账号")];
    for (NSInteger n=1;n<=10;n++) [self.account addItemWithTitle:[NSString stringWithFormat:@"账号 %02ld",(long)n]];
    self.hours=[NSPopUpButton new]; [self.hours addItemsWithTitles:@[L(@"最近 1 小时"),L(@"最近 24 小时"),L(@"最近 7 天")]];
    [self.hours selectItemAtIndex:1]; self.account.target=self; self.hours.target=self; self.account.action=self.hours.action=@selector(rangeChanged:);
    self.account.accessibilityLabel=L(@"账号"); self.hours.accessibilityLabel=L(@"报告时段");
    self.markButton=[self button:@"标记收到停用通知" action:@selector(mark:)];
    self.saveButton=[self button:@"保存脱敏报告" action:@selector(save:)]; self.saveButton.enabled=NO;
    [stack addArrangedSubview:[NSStackView stackViewWithViews:@[self.account,self.hours,self.markButton,
        [self button:@"预览报告" action:@selector(preview:)],self.saveButton]]];
    [self showTime]; [self setRecording:NO message:L(@"尚未记录。")]; [win center]; return self;
}
- (void)pickLog:(id)sender {
    NSOpenPanel *picker=[NSOpenPanel openPanel];
    picker.allowedContentTypes=@[[UTType typeWithFilenameExtension:@"log"],[UTType typeWithFilenameExtension:@"jsonl"]];
    [picker beginSheetModalForWindow:self.window completionHandler:^(NSModalResponse result){
        if(result==NSModalResponseOK){
            if(self.recording)[self previewLog:picker.URL.path];
            else {self.source.stringValue=picker.URL.path;[self rangeChanged:nil];}
        }
    }];
}
- (void)controlTextDidChange:(NSNotification *)note { [self rangeChanged:nil]; }
- (NSArray<NSTextField *> *)inputs { return @[self.source,self.ingress,self.nodes,self.trace,self.iface,self.gateway]; }
- (void)rememberInputs {
    NSArray *values=[[self inputs] valueForKey:@"stringValue"];
    if(![values isEqual:[self.preferences arrayForKey:@"networkRecordingInputs"]] &&
       ([[values componentsJoinedByString:@""] length] || [self.preferences objectForKey:@"networkRecordingInputs"]))
        [self.preferences setObject:values forKey:@"networkRecordingInputs"];
}
- (void)setAutomaticRecording:(BOOL)on {
    if(self.automatic==on)return;
    self.automatic=on;
    if(!on){[self stopForReason:@"disabled"];return;}
    if(self.stopping){self.restartAfterStop=YES;return;}
    if(self.recording){[self rememberInputs];return;}
    if(self.starting)return;
    NSArray<NSTextField *> *fields=[self inputs];
    NSArray *saved=[self.preferences arrayForKey:@"networkRecordingInputs"];
    if(![[[fields valueForKey:@"stringValue"] componentsJoinedByString:@""] length] && saved){
        BOOL valid=saved.count==fields.count;
        for(id value in saved)valid=valid && [value isKindOfClass:NSString.class] && [value length]<=65536;
        if(valid){for(NSUInteger i=0;i<fields.count;i++)fields[i].stringValue=saved[i];}
        else [self warn:L(@"上次的日志设置不可读，本次只用系统证据。")];
    }
    [self beginRecording:YES];
}
static NSString *DurationText(long long ms) {
    long long s=ms/1000;return [NSString stringWithFormat:@"%02lld:%02lld:%02lld",s/3600,s/60%60,s%60];
}
- (void)showTime {
    NSInteger n=self.account.indexOfSelectedItem;
    long long ms=self.elapsed.count==11 && n>=0 && n<11 ? self.elapsed[n].longLongValue : 0;
    self.clockLabel.stringValue=[NSString stringWithFormat:@"%@ %@　%@ %@",L(@"本次有效监测"),DurationText(self.monitorMs),
        n>0?L(@"所选实例受监测"):L(@"至少一个实例受监测"),DurationText(ms)];
}
- (void)warn:(NSString *)text { self.state.stringValue=text; if(self.automatic || self.recordingSession)self.onEvent(0,text,YES); }
- (BOOL)canPauseRecording { return (self.recording || self.starting) && !self.stopping; }
- (NSString *)recordingStatus {
    return self.stopping ? L(@"正在停止记录…") : self.state.stringValue;
}
- (void)pauseRecording { [self stopForReason:@"pause"]; }
- (NSString *)interruption:(NSString *)reason {
    if(!self.recordingSession)return reason;
    NSString *stamp=[NSDateFormatter localizedStringFromDate:NSDate.date dateStyle:NSDateFormatterShortStyle timeStyle:NSDateFormatterMediumStyle];
    NSString *text=[NSString stringWithFormat:@"%@　发现时间 %@",reason,stamp];
    if(self.lastValidMs>0) {
        NSDate *last=[NSDate dateWithTimeIntervalSince1970:self.lastValidMs/1000.0];
        text=[text stringByAppendingFormat:@"　最后有效采样 %@",[NSDateFormatter localizedStringFromDate:last dateStyle:NSDateFormatterShortStyle timeStyle:NSDateFormatterMediumStyle]];
    }
    return text;
}
- (void)failed:(NSString *)reason {
    NSString *text=[self interruption:reason];
    self.starting=self.stopping=self.restartAfterStop=NO; [self setRecording:NO message:text]; [self warn:text];self.recordingSession=nil;
}
- (NSTextField *)field:(NSString *)title stack:(NSStackView *)stack {
    NSTextField *label=[NSTextField labelWithString:L(title)], *box=[NSTextField new];
    box.accessibilityLabel=L(title); [stack addArrangedSubview:label]; [stack addArrangedSubview:box];
    [box.widthAnchor constraintEqualToAnchor:stack.widthAnchor].active=YES; return box;
}
- (NSButton *)button:(NSString *)title action:(SEL)action { return [NSButton buttonWithTitle:L(title) target:self action:action]; }
- (void)toggleEvidence:(NSButton *)button { self.evidence.hidden=button.state!=NSControlStateValueOn; }
- (void)setRecording:(BOOL)active message:(NSString *)text {
    self.recording=active; self.startButton.enabled=!active && !self.starting; self.stopButton.enabled=active && !self.stopping; self.markButton.enabled=active;
    if ((active || self.starting) && !self.stopping && !self.powerObservers && self.recordingSession) {
        NSString *session=self.recordingSession;
        __weak NetworkMonitor *weak=self;
        self.powerObservers=ObserveRecordingPower(NSWorkspace.sharedWorkspace.notificationCenter,^(NSString *stage,long long when) {
            NetworkMonitor *monitor=weak;
            if (monitor.input && !monitor.stopping && (monitor.recording || monitor.starting) &&
                [session isEqual:monitor.recordingSession])
                [monitor send:@{@"op":@"power",@"stage":stage,@"asOfMs":@(when)}];
        });
    } else if (!active && !self.starting) [self removePowerObservers];
    self.chooseLog.title=L(active?@"核对其他 Clash 日志…":@"选择 Clash 日志…");
    self.chooseLog.enabled=!self.starting;
    self.source.enabled=self.ingress.enabled=self.nodes.enabled=!active && !self.starting; self.state.stringValue=text;
    self.trace.enabled=self.iface.enabled=self.gateway.enabled=!active && !self.starting;
    [self.timer invalidate]; self.timer=nil;
    if (active) {
        __weak NetworkMonitor *weak=self;
        self.timer=[NSTimer timerWithTimeInterval:3 repeats:YES block:^(NSTimer *timer){[weak sendRoots];}];
        [NSRunLoop.mainRunLoop addTimer:self.timer forMode:NSRunLoopCommonModes];
    }
}
- (BOOL)ensureWorker {
    if (self.worker) return YES;
    NSURL *url=[[NSBundle.mainBundle.bundleURL URLByAppendingPathComponent:@"Contents/Helpers"] URLByAppendingPathComponent:@"ClaudeNetworkObserver"];
    NSTask *task=[NSTask new]; task.executableURL=url; NSPipe *inPipe=[NSPipe pipe], *outPipe=[NSPipe pipe];
    // Back pressure or a dead observer must never block or signal the manual launcher.
    int writer=inPipe.fileHandleForWriting.fileDescriptor;
    int flags=fcntl(writer,F_GETFL);
    if (flags<0 || fcntl(writer,F_SETFL,flags|O_NONBLOCK)<0 || fcntl(writer,F_SETNOSIGPIPE,1)<0) {
        [self failed:L(@"无法建立非阻塞记录通道。")]; return NO;
    }
    task.standardInput=inPipe; task.standardOutput=outPipe; task.standardError=NSFileHandle.fileHandleWithNullDevice;
    NSError *error=nil;
    if (![task launchAndReturnError:&error]) { [self failed:L(@"本机监测组件无法启动。")]; return NO; }
    self.worker=task; self.input=inPipe.fileHandleForWriting; self.output=outPipe.fileHandleForReading; self.pending=[NSMutableData data];
    __weak NetworkMonitor *weak=self; __weak NSTask *sourceTask=task;
    self.output.readabilityHandler=^(NSFileHandle *h){
        NSData *data=h.availableData; if (!data.length) h.readabilityHandler=nil;
        dispatch_async(dispatch_get_main_queue(), ^{
            NetworkMonitor *monitor=weak; if (!monitor || !sourceTask || monitor.worker!=sourceTask) return;
            if (data.length) [monitor consume:data]; else { [monitor disconnect]; [monitor failed:L(@"监测进程已结束，后续时段未记录。")]; }
        });
    }; return YES;
}
- (void)send:(NSDictionary *)command {
    if (!self.input) return;
    NSData *body=[NSJSONSerialization dataWithJSONObject:command options:0 error:nil];
    if (!body) return; NSMutableData *line=[body mutableCopy]; [line appendBytes:"\n" length:1];
    ssize_t written=write(self.input.fileDescriptor,line.bytes,line.length);
    if (written!=(ssize_t)line.length) {
        [self disconnect]; [self failed:L(@"记录通道不可用，后续时段未记录。")];
    }
}
- (BOOL)acceptsLaunch:(NSDictionary *)attempt {
    return (self.recording || self.starting) && !self.stopping && [self.recordingSession isEqual:attempt[@"session"]];
}
- (NSDictionary *)beginLaunch:(NSInteger)account entry:(NSString *)entry {
    if (!(self.recording || self.starting) || self.stopping || !self.recordingSession) return nil;
    NSDictionary *attempt=@{@"session":self.recordingSession, @"attempt":NSUUID.UUID.UUIDString.lowercaseString,
                            @"account":@(account), @"entryPoint":entry};
    [self recordLaunch:attempt stage:@"click" identity:nil];
    return attempt;
}
- (void)recordLaunch:(NSDictionary *)attempt stage:(NSString *)stage identity:(NSDictionary *)identity {
    if (![self acceptsLaunch:attempt]) return;
    [self send:@{@"op":@"launch", @"attempt":attempt[@"attempt"], @"account":attempt[@"account"],
        @"entryPoint":attempt[@"entryPoint"], @"stage":stage,
        @"pid":identity[@"pid"] ?: @0, @"born":identity[@"born"] ?: @0,
        @"asOfMs":@((long long)(NSDate.date.timeIntervalSince1970*1000))}];
}
- (void)sendRoots { [self send:RecordingRootsCommand(self.instances())]; }
- (void)instanceInventoryChanged {
    if ((self.recording || self.starting) && !self.stopping) [self sendRoots];
}
- (void)start:(id)sender { [self beginRecording:NO]; }
- (void)beginRecording:(BOOL)automatic {
    if(self.recording || self.starting || self.stopping || ![self ensureWorker])return;
    self.recordingSession=NSUUID.UUID.UUIDString;self.lastValidMs=0;
    self.starting=YES; [self setRecording:NO message:L(@"正在开启记录…")]; [self sendRoots];
    struct proc_bsdinfo master={0};
    long long masterBorn=proc_pidinfo(getpid(),PROC_PIDTBSDINFO,0,&master,sizeof(master))==sizeof(master)
        ? (long long)master.pbi_start_tvsec*1000+master.pbi_start_tvusec/1000 : 0;
    [self send:@{@"op":@"start",@"masterBornMs":@(masterBorn),@"automatic":@(automatic),@"log":self.source.stringValue,@"ingress":self.ingress.stringValue,
        @"trace":self.trace.stringValue,@"interface":self.iface.stringValue,@"gateway":self.gateway.stringValue,
        @"nodes":[self.nodes.stringValue stringByReplacingOccurrencesOfString:@";" withString:@"\n"]}];
}
- (void)stop:(id)sender { [self stopForReason:@"pause"]; }
- (void)removePowerObservers {
    for (id token in self.powerObservers) [NSWorkspace.sharedWorkspace.notificationCenter removeObserver:token];
    self.powerObservers=nil;
}
- (void)stopForReason:(NSString *)reason {
    self.restartAfterStop=NO;
    [self removePowerObservers];
    if((self.recording || self.starting) && !self.stopping){self.stopping=YES;self.stopButton.enabled=NO;[self send:@{@"op":@"stop",@"reason":reason}];}
}
- (void)mark:(id)sender { [self send:@{@"op":@"mark",@"account":@(self.account.indexOfSelectedItem)}]; }
- (void)resetRunPicker {
    [self.runPicker removeAllItems];[self.runPicker addItemWithTitle:L(@"定位运行…")];self.runPicker.enabled=NO;
}
- (void)indexReport {
    [self resetRunPicker];
    [self.report enumerateSubstringsInRange:NSMakeRange(0,self.report.length) options:NSStringEnumerationByLines
        usingBlock:^(NSString *line, NSRange range, NSRange enclosingRange, BOOL *stop) {
            if (![line hasPrefix:@"账号 "] || [line rangeOfString:@" · 本次运行 PID "].location==NSNotFound) return;
            NSString *title=[line componentsSeparatedByString:@" · 最后一次看见"].firstObject;
            [self.runPicker addItemWithTitle:title];
            self.runPicker.lastItem.representedObject=[NSValue valueWithRange:range];
        }];
    self.runPicker.enabled=self.runPicker.numberOfItems>1;
}
- (void)jumpToRun:(id)sender {
    NSValue *value=self.runPicker.selectedItem.representedObject;
    if (!value || !self.report) return;
    self.section.selectedSegment=1; [self showSection:nil];
    NSRange range=value.rangeValue;
    if (NSMaxRange(range)<=self.viewText.string.length) {
        [self.viewText setSelectedRange:range];[self.viewText scrollRangeToVisible:range];
    }
}
- (void)rangeChanged:(id)sender {self.reportRequest++;self.saveButton.enabled=NO;[self resetRunPicker];[self showTime];}
- (void)rangeCommand:(NSString *)op {
    if (![self ensureWorker]) return;
    [self send:@{@"op":op,@"request":@(self.reportRequest),@"log":self.reportLog ?: @"",@"nodes":[self.nodes.stringValue stringByReplacingOccurrencesOfString:@";" withString:@"\n"],@"account":@(self.account.indexOfSelectedItem),@"hours":@[@1,@24,@168][self.hours.indexOfSelectedItem]}];
}
- (void)previewLog:(NSString *)path { [self rangeChanged:nil];self.reportLog=path;[self rangeCommand:@"preview"]; }
- (void)preview:(id)sender { [self previewLog:self.source.stringValue]; }
- (void)save:(id)sender { [self rangeCommand:@"export"]; }
- (void)showSection:(id)sender { self.viewText.string=self.section.selectedSegment==1 ? self.report ?: @"" : self.liveText; }
- (void)consume:(NSData *)chunk {
    [self.pending appendData:chunk]; if(self.pending.length>12*1024*1024){[self disconnect];[self failed:L(@"记录通道中断，后续时段未记录。")];return;}
    while(self.pending.length){
        const char *start=self.pending.bytes, *newline=memchr(start,'\n',self.pending.length); if(!newline)break;
        NSUInteger len=(NSUInteger)(newline-start); NSData *line=[self.pending subdataWithRange:NSMakeRange(0,len)];
        [self.pending replaceBytesInRange:NSMakeRange(0,len+1) withBytes:NULL length:0];
        NSDictionary *msg=[NSJSONSerialization JSONObjectWithData:line options:0 error:nil];
        if (![msg isKindOfClass:NSDictionary.class]||![msg[@"text"] isKindOfClass:NSString.class])continue;
        if(msg[@"request"] && [msg[@"request"] integerValue]!=self.reportRequest)continue;
        NSString *type=msg[@"type"],*text=msg[@"text"];
        if([type isEqual:@"event"]||[type isEqual:@"alert"]){
            [self.liveText appendFormat:@"%@\n",text];
            if(self.liveText.length>80000){NSRange range=[self.liveText rangeOfString:@"\n" options:0 range:NSMakeRange(20000,self.liveText.length-20000)];if(range.location!=NSNotFound)[self.liveText deleteCharactersInRange:NSMakeRange(0,NSMaxRange(range))];}
            if(self.section.selectedSegment==0){self.viewText.string=self.liveText;[self.viewText scrollRangeToVisible:NSMakeRange(self.liveText.length,0)];}
            if ([msg[@"route"] boolValue] || [type isEqual:@"alert"]) self.onEvent([msg[@"account"] integerValue],text,[type isEqual:@"alert"]);
        } else if([type isEqual:@"report"]){self.report=text;[self indexReport];self.section.selectedSegment=1;[self showSection:nil];self.saveButton.enabled=[text hasPrefix:@"Claude Master"];}
        else if([type isEqual:@"started"]){
            self.starting=NO;self.elapsed=nil;self.monitorMs=0;[self showTime];
            [self setRecording:YES message:[text stringByAppendingFormat:@" · %@",L(@"关闭详情后继续记录。")]];
            self.section.selectedSegment=0;[self showSection:nil];if(self.automatic && [msg[@"inputsOK"] boolValue])[self rememberInputs];
        } else if([type isEqual:@"clock"]){
            if ([msg[@"lastValidMs"] longLongValue]>0) self.lastValidMs=[msg[@"lastValidMs"] longLongValue];
            if([msg[@"elapsed"] isKindOfClass:NSArray.class] && [msg[@"elapsed"] count]==11){
                self.elapsed=msg[@"elapsed"];self.monitorMs=[msg[@"monitorMs"] longLongValue];[self showTime];}
        } else if([type isEqual:@"stopped"]){
            self.starting=self.stopping=NO;[self setRecording:NO message:text];
            if([text hasPrefix:@"写入中断"])[self warn:[self interruption:text]];
            self.recordingSession=nil;
            if(self.automatic && self.restartAfterStop){self.restartAfterStop=NO;[self beginRecording:YES];}
        } else if([type isEqual:@"error"]){self.starting=NO;[self setRecording:self.recording message:text];[self warn:text];}
        else if([type isEqual:@"saved"]){self.state.stringValue=text;}
    }
}
- (void)disconnect {
    self.output.readabilityHandler=nil;
    [self.input closeAndReturnError:nil]; [self.output closeAndReturnError:nil];
    self.input=nil; self.output=nil; self.worker=nil; self.pending=nil; self.saveButton.enabled=NO;
}
- (void)finish { [self stopForReason:@"quit"]; self.automatic=self.starting=self.stopping=self.restartAfterStop=NO; [self disconnect]; [self setRecording:NO message:L(@"记录已停止")]; }
- (void)windowWillClose:(NSNotification *)note {
    if(!self.recording && !self.starting && !self.stopping)[self disconnect];
}
@end
