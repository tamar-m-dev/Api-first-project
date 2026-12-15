"""PreToolUse hook: stop Claude from changing anything in the test project.

Claude Code sends the pending tool call as JSON on stdin. If the call would change a file
under my_shop.Tests/, this script answers "deny", so the call never runs and Claude is told
to ask the user in the chat instead. Anything else is allowed to continue normally.

"deny" is used rather than "ask" because the VS Code session does not show the "ask" prompt,
so changes went through without the user seeing them.
"""

import json
import re
import sys

TEST_FOLDER = "my_shop.tests"

FILE_TOOLS = {"Edit", "Write", "MultiEdit", "NotebookEdit"}

# Shell commands that mention the test folder are only a problem if they can change files.
# Read-only commands such as `dotnet test`, `grep` or `cat` are let through.
WRITE_PATTERNS = [
    r"\bsed\s+(-\w*\s+)*-i",
    r"\b(mv|cp|rm|rmdir|touch|tee|truncate)\b",
    r"\bgit\s+(mv|rm|checkout|restore|reset|apply)\b",
    r"\b(python|python3|py|node|perl|ruby)\b",
    r"\b(Set-Content|Add-Content|Out-File|Remove-Item|Move-Item|Copy-Item|New-Item|Rename-Item)\b",
    r"\bdotnet\s+(new|add|remove|format)\b",
]

# A redirect counts only when it writes into the test folder, so text such as
# "<name@example.com>" in a commit message is not mistaken for one.
REDIRECT_INTO_TESTS = r"(?<![<>=!-])>{1,2}\s*['\"]?[^\s'\"|;&]*my_shop\.tests"

DENY_REASON = (
    "Changing files in my_shop.Tests is blocked by the protect_tests hook. "
    "Do not try another way around it. Tell the user which test you want to change and why, "
    "and let the user make the change or switch the hook off for it."
)


def mentions_test_folder(text: str) -> bool:
    return TEST_FOLDER in text.replace("\\", "/").lower()


def file_tool_targets_tests(tool_input: dict) -> bool:
    path = tool_input.get("file_path") or tool_input.get("notebook_path") or ""
    return mentions_test_folder(path)


def shell_command_changes_tests(tool_input: dict) -> bool:
    command = tool_input.get("command", "")
    if not mentions_test_folder(command):
        return False
    if re.search(REDIRECT_INTO_TESTS, command.replace("\\", "/"), re.IGNORECASE):
        return True
    return any(re.search(pattern, command, re.IGNORECASE) for pattern in WRITE_PATTERNS)


def deny() -> None:
    print(json.dumps({
        "hookSpecificOutput": {
            "hookEventName": "PreToolUse",
            "permissionDecision": "deny",
            "permissionDecisionReason": DENY_REASON,
        }
    }))


def main() -> None:
    try:
        event = json.load(sys.stdin)
    except json.JSONDecodeError:
        return  # Never block Claude because of a malformed event.

    tool_name = event.get("tool_name", "")
    tool_input = event.get("tool_input") or {}

    if tool_name in FILE_TOOLS and file_tool_targets_tests(tool_input):
        deny()
    elif tool_name == "Bash" and shell_command_changes_tests(tool_input):
        deny()


if __name__ == "__main__":
    main()
