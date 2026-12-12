#!/bin/zsh
# 无参数时构建签名测试包并运行全部自检。单项复测只使用这个独立构建，不打开已安装应用。
set -euo pipefail
cd "${0:A:h}/.."
mode="${1:---all}"
case "$mode" in
    --check|--build|--self-test|--manual-open-self-test|--ui-self-test|--all) ;;
    *) print -u2 "用法：$0 [--check|--build|--self-test|--manual-open-self-test|--ui-self-test]"; exit 2 ;;
esac
out="$PWD/build/mac-login-qa"
app="$out/Claude 启动器.app"
binary="$app/Contents/MacOS/ClaudeLauncher"
[[ ! -L build && ! -L "$out" ]] || { print -u2 '测试输出目录不能是符号链接'; exit 1; }
mkdir -p build
fixture=$(mktemp -d "$PWD/build/.mac-test.XXXXXXXX")
trap 'rm -rf -- "$fixture"; if [[ -n "${temp:-}" ]]; then rm -rf -- "$temp"; fi' EXIT
# Foundation 不一定使用 TMPDIR。先独占创建子目录，再让 dirhelper 和命令行工具使用同一目录。
temp=$(mktemp -d "$(/usr/bin/getconf DARWIN_USER_TEMP_DIR)claude-master.XXXXXXXX")
export DIRHELPER_USER_DIR_SUFFIX="${temp:t}" TMPDIR="$temp/"
export SIGN_KEYCHAIN="${SIGN_KEYCHAIN:-$HOME/Library/Keychains/login.keychain-db}"
export SIGN_IDENTITY="ClaudeLauncher Local Signing"
if [[ "$mode" == --all || "$mode" == --build ]]; then
    # 仅复用本地已有的 Go 工具链。测试不下载模块或工具链。
    export GOPROXY=off GOTOOLCHAIN=local
    cached="$(go env GOMODCACHE)/golang.org/toolchain@v0.0.1-go1.26.11.darwin-$(go env GOHOSTARCH)/bin"
    if [[ -x "$cached/go" ]]; then export PATH="$cached:$PATH"; fi
fi
export HOME="$fixture/home" CFFIXED_USER_HOME="$fixture/home"
unset CLAUDE_CONFIG_DIR
mkdir -p "$HOME/Library/"{'Application Support/Claude Launcher',Preferences,Caches,Logs}
sdk="${SDKROOT:-/Library/Developer/CommandLineTools/SDKs/MacOSX15.4.sdk}"
[[ -d "$sdk" ]] || sdk=$(xcrun --show-sdk-path)
xcrun clang -isysroot "$sdk" -fobjc-arc -framework Foundation -x objective-c -o "$fixture/check" - <<'OBJC'
#import <Foundation/Foundation.h>
int main(void) {
    @autoreleasepool {
        NSString *home = @(getenv("HOME")), *temp = @(getenv("TMPDIR"));
        NSString *support = NSSearchPathForDirectoriesInDomains(NSApplicationSupportDirectory,NSUserDomainMask,YES).firstObject;
        NSString *cache = NSSearchPathForDirectoriesInDomains(NSCachesDirectory,NSUserDomainMask,YES).firstObject;
        if (![NSHomeDirectory() isEqual:home] || ![support isEqual:[home stringByAppendingPathComponent:@"Library/Application Support"]] ||
            ![cache isEqual:[home stringByAppendingPathComponent:@"Library/Caches"]] ||
            ![NSTemporaryDirectory().stringByResolvingSymlinksInPath isEqual:temp.stringByResolvingSymlinksInPath]) return 1;
        // CFFIXED_USER_HOME 不能重定向 cfprefsd。自检使用自己的文件偏好，不改真实偏好域。
        for (NSString *dir in @[[support stringByAppendingPathComponent:@"Claude Launcher"],cache,
                                [home stringByAppendingPathComponent:@"Library/Preferences"],[home stringByAppendingPathComponent:@"Library/Logs"],temp]) {
            NSString *path = [dir stringByAppendingPathComponent:@"probe.plist"];
            if (![@{@"test":@YES} writeToFile:path atomically:YES] || ![[NSDictionary dictionaryWithContentsOfFile:path][@"test"] boolValue]) return 1;
        }
        puts("PASS: isolated Foundation HOME, Application Support, Caches, local preference files, logs and temporary directory");
    }
}
OBJC
"$fixture/check" || { print -u2 '隔离目录核验失败，未执行应用测试'; exit 1; }
[[ "$mode" != --check ]] || exit 0
if [[ "$mode" == --all || "$mode" == --build ]]; then
    /bin/zsh scripts/build.sh "$out"
fi
/usr/bin/codesign --verify --deep --strict --verbose=2 "$app"
if [[ "$mode" == --all || "$mode" == --ui-self-test ]]; then
    images=$(mktemp -d "$PWD/build/mac-ui.XXXXXXXX")
    print -r -- "离屏截图 $images"
fi
cd "$fixture"
case "$mode" in
    --build) ;; # build.sh 已运行 --self-test
    --all) "$binary" --manual-open-self-test; "$binary" --ui-self-test "$images" ;;
    --ui-self-test) "$binary" --ui-self-test "$images" ;;
    *) "$binary" "$mode" ;;
esac
