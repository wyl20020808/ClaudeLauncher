"""Host-side source contract check. Actual AppKit dispatch is checked by --self-test on Mac."""

from pathlib import Path
import re
import subprocess


project = Path(__file__).resolve().parents[1]
baseline = "97b539d5b264629b3c18b68bed9a8b4b932daa75"
previous = subprocess.check_output(
    ["git", "show", f"{baseline}:src/main.m"], cwd=project
).decode("utf-8")
source = (project / "src/main.m").read_text(encoding="utf-8")


def configuration(text):
    block = re.search(
        r"NSWorkspaceOpenConfiguration \*config\s*=\s*\[NSWorkspaceOpenConfiguration configuration\];"
        r'.*?unsetenv\("CLAUDE_CONFIG_DIR"\);',
        text,
        re.DOTALL,
    )
    assert block, "missing manual configuration"
    # Keep whitespace inside string literals so directory and link values remain exact.
    tokens = re.findall(r'"(?:\\.|[^"\\])*"|//[^\n]*|[^\s]', block[0])
    return [token for token in tokens if not token.startswith("//")]


def body(name):
    start = source.index(name)
    return source[start : source.index("\n}", start) + 2]


assert configuration(source) == configuration(previous), "original launch inputs changed"
assert "--claude-master-launch-id" not in source
dispatch = body("static void SubmitManualLaunch(")
assert dispatch.count("openApplicationAtURL:") == 1
after_observation = dispatch[dispatch.index("[monitor recordLaunch:") :]
assert dispatch.index(after_observation) > dispatch.index("unsetenv(")
assert "if (" not in after_observation and "config." not in after_observation
checked = body("- (void)openCheckedAccount:")
assert checked.count("SubmitManualLaunch(") == 1
assert re.search(r"if \(pids.count == 1\) \{ \[self activatePID:.*?; return; \}", checked)
activation = body("- (void)activatePID:")
assert activation.count("SubmitManualActivation(") == 1 and "SubmitManualLaunch(" not in activation
dispatch = body("static BOOL SubmitManualActivation(")
assert "openApplicationAtURL:" not in dispatch
for call in (
    "yieldActivationToApplication:app",
    "activateFromApplication:NSRunningApplication.currentApplication options:NSApplicationActivateAllWindows",
    "activateWithOptions:NSApplicationActivateAllWindows | NSApplicationActivateIgnoringOtherApps",
):
    assert previous.count(call) == 1 and dispatch.count(call) == 1
print(f"PASS: macOS launch inputs match {baseline[:7]}, cold-open and activation call sites checked")
