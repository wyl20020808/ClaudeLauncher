"""Guard OS call sites. The signed AppKit self-test also exercises the request flow."""
from pathlib import Path
import re

project = Path(__file__).resolve().parents[1]
source = (project / "src/main.m").read_text()
production = source[:source.index("static void TestLogStorage(")]
settings = (project / "src/Settings.m").read_text().split("void TestSettings(")[0]
files = [p for p in (project / "src").glob("*.m") if p.name != "main.m"]
mac = production + "".join(p.read_text() for p in files)
errors = []


def check(ok, message):
    if not ok:
        errors.append(message)


for word in ("SubmitManualActivation", "activatePID:", "closeAccount:", "RegisterEventHotKey",
             "hotKeyPressed:", "offerUpdateQuitIfReady", "storageRiskAccepted", "AXUIElementPerformAction",
             "AXUIElementSetAttributeValue", "yieldActivationToApplication:", "activateFromApplication:",
             " unhide]", " forceTerminate]", " terminate]", "self.launchLink", "self.launchPrompt"):
    check(word not in mac, "unexpected control or bypass: " + word)
for word in ("globalHotkeys", "restoreMinimized"):
    check(word not in production + settings, "obsolete preference: " + word)
check(mac.count("openApplicationAtURL:") == 1 and production.count("SubmitManualLaunch(") == 2,
      "only the validated manual request may submit once")
check(all("other activateWithOptions" in line for line in mac.splitlines() if "activateWithOptions:" in line),
      "activation is reserved for the other Master window")
check("action:@selector(beginLogin:)" in production, "missing re-login protection")
check("connect(" not in (project / "src/ProxyCheck.m").read_text(), "active probe")
check("CFBundleURLTypes" not in (project / "scripts/build.sh").read_text(), "protocol handler")
check("--claude-master-launch-id" not in mac, "unexpected launch argument")
dispatch = re.search(r"static void SubmitManualLaunch\(.*?\n}", source, re.S)[0]
for text in ("createsNewApplicationInstance=YES", "config.activates=NO", 'unsetenv("CLAUDE_CONFIG_DIR")', "--user-data-dir=",
             "ProfilePath(account)", "CLAUDE_CONFIG_DIR", "arrayByAddingObject:link"):
    check(text in dispatch, "missing launch input: " + text)
check(dispatch.index("unsetenv(") < dispatch.index("[monitor recordLaunch:") < dispatch.index("[workspace openApplication"),
      "observation cannot supply launch inputs")
check(production.count("[self markUsed:") == 1 and "verifyPendingLaunches" in production,
      "only a verified visible receipt may mark recent use")
if errors:
    raise SystemExit("\n".join(errors))
print("PASS: passive macOS controls, manual cold dispatch only, no account shortcuts or URL handler")
