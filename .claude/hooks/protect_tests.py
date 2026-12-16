"""PreToolUse hook: stop Claude from changing the tests, or this guard, without the user.

Protected:
  - my_shop.Tests/                                    the tests
  - .claude/hooks/                                    this hook
  - .claude/settings*.json and ~/.claude/settings*.json   where hooks are registered or switched off

Claude Code sends each pending tool call as JSON on stdin. When a call could change a
protected path, the script answers "deny" (not "ask": the VS Code session does not show the
"ask" prompt, so changes went through unseen).

File tools (Edit, Write, ...) are checked by their real path, so short names (MY_SHO~1)
and links are resolved first.

Shell commands are checked in three steps:
  1. A redirect (> or >>) into a protected path is denied.
  2. Git commands that rewrite files (checkout, restore, revert, cherry-pick, stash, merge,
     rebase, pull, apply, ...) are checked with git itself and denied if they would touch a
     protected path. Unknown git commands are denied.
  3. If the command can reach a protected path at all, every part of it must be a read-only
     command (READ_ONLY_COMMANDS). A command reaches a protected path when it contains its
     name, a wildcard that matches it, a Windows short name, a variable or brace expansion
     next to "shop"/"test"/"claude"/"hook"/"setting", a parent folder of it (such as "."),
     an archive to extract, a patch, or runs a script or inline code that mentions those
     words; or when the current folder is inside a protected folder.

Code that hides a path on purpose (for example built from character codes) cannot be found
by reading text. The CLAUDE.md rule covers that.

Check the hook against the known attacks with: python protect_tests.py --self-test
"""

import fnmatch
import json
import os
import re
import shlex
import subprocess
import sys
import tempfile

HOOK_PATH = os.path.realpath(__file__)
ROOT = os.path.realpath(
    os.environ.get("CLAUDE_PROJECT_DIR") or os.path.join(os.path.dirname(HOOK_PATH), "..", "..")
)
HOME = os.path.expanduser("~")

TESTS_DIR = os.path.join(ROOT, "my_shop.Tests")
PROTECTED_DIRS = [TESTS_DIR, os.path.join(ROOT, ".claude", "hooks")]
PROTECTED_FILES = [
    os.path.join(base, ".claude", name)
    for base in (ROOT, HOME)
    for name in ("settings.json", "settings.local.json")
]
CLAUDE_DIRS = [os.path.join(ROOT, ".claude"), os.path.join(HOME, ".claude")]

FILE_TOOLS = {"Edit", "Write", "MultiEdit", "NotebookEdit"}

PROTECTED_WORDS = ["my_shop.tests", ".claude", "disableallhooks"]
PROTECTED_NAMES = ["my_shop.tests", ".claude"]
HINT_WORDS = ["shop", "test", "claude", "hook", "setting"]
OBFUSCATION = re.compile(r"\$[{(\w']|%\w+%|`|\{[^}\s]*,[^}\s]*\}|\\x[0-9a-f]{2}", re.IGNORECASE)
SHORT_NAME = re.compile(r"~\d")
WILDCARD = re.compile(r"[*?\[]")

READ_ONLY_COMMANDS = {
    "ls", "dir", "cat", "head", "tail", "wc", "grep", "diff", "cmp", "stat", "file", "pwd",
    "echo", "printf", "true", "false", "cut", "tr", "jq", "nl", "column", "which", "where",
    "basename", "dirname", "realpath", "popd",
}
INTERPRETERS = {
    "python", "python3", "py", "node", "deno", "perl", "ruby", "php",
    "bash", "sh", "zsh", "pwsh", "powershell", "cmd",
}
INLINE_CODE_FLAGS = {"-c", "-e", "-", "-command", "/c", "/k", "-encodedcommand"}
EXTRACTORS = {"tar", "bsdtar", "unzip", "7z", "7za", "jar", "expand-archive", "patch"}
DOTNET_READ_ONLY = {"test", "build", "restore", "list", "clean", "--info", "--version", "--list-sdks"}
FIND_WRITES = {"-delete", "-exec", "-execdir", "-ok", "-okdir", "-fprint", "-fprint0", "-fprintf", "-fls"}

GIT_SAFE = {
    "status", "diff", "log", "show", "blame", "ls-files", "ls-tree", "branch", "add", "commit",
    "push", "fetch", "tag", "remote", "rev-parse", "rev-list", "describe", "shortlog", "reflog",
    "grep", "config", "cat-file", "merge-base", "name-rev", "show-ref", "for-each-ref",
    "count-objects", "help", "version", "--version", "notes", "gc", "prune", "fsck",
    "check-ignore", "var",
}
BRANCH_NAME_OPTIONS = {"-b", "-B", "-c", "-C", "--orphan"}

GUIDANCE = (
    " Do not try another way around it. Tell the user what you want to change and why, "
    "and let the user make the change or switch the hook off for it."
)


# ---------- paths ----------

def normalize(path):
    return os.path.normcase(os.path.realpath(path))


def to_path(token, cwd):
    token = token.strip().strip("'\"")
    if not token or token.startswith("-") or re.search(r"[<>|\n]", token):
        return None
    try:
        token = os.path.expanduser(token)
        drive = re.match(r"^/([a-zA-Z])(/|$)", token)
        if drive:
            token = drive.group(1) + ":/" + token[3:]
        if not os.path.isabs(token):
            token = os.path.join(cwd, token)
        return normalize(token)
    except (OSError, ValueError):
        return None


def is_inside(path, folder):
    folder = normalize(folder)
    return path == folder or path.startswith(folder.rstrip("\\/") + os.sep)


def is_protected_path(path):
    if not path:
        return False
    return any(is_inside(path, d) for d in PROTECTED_DIRS) or any(path == normalize(f) for f in PROTECTED_FILES)


def is_guarded_folder(path):
    return is_protected_path(path) or any(is_inside(path, d) for d in CLAUDE_DIRS)


def is_parent_of_protected(path):
    return bool(path) and os.path.isdir(path) and any(
        is_inside(normalize(d), path) for d in PROTECTED_DIRS + CLAUDE_DIRS
    )


# ---------- text ----------

def mentions_protected(text):
    lowered = text.replace("\\", "/").lower()
    if any(word in lowered for word in PROTECTED_WORDS):
        return True
    if SHORT_NAME.search(text):
        return True
    return bool(OBFUSCATION.search(text)) and any(hint in lowered for hint in HINT_WORDS)


def has_hint(text):
    lowered = text.replace("\\", "/").lower()
    return mentions_protected(text) or any(hint in lowered for hint in HINT_WORDS)


def wildcard_reaches_protected(token):
    if not WILDCARD.search(token):
        return False
    parts = re.split(r"[\\/]", token.strip("'\"").lower())
    return any(
        fnmatch.fnmatchcase(name, part)
        for part in parts if WILDCARD.search(part)
        for name in PROTECTED_NAMES
    )


def token_reaches_protected(token, cwd, include_parents=True):
    if mentions_protected(token) or wildcard_reaches_protected(token):
        return True
    path = to_path(token, cwd)
    return is_protected_path(path) or (include_parents and is_parent_of_protected(path))


# ---------- shell parsing ----------

HEREDOC = re.compile(r"<<-?\s*(['\"]?)(\w+)\1")
SEPARATORS = re.compile(r"&&|\|\||\$\(|[;|&\n(){}`]")
REDIRECT = re.compile(r"(?<![=\-<])>{1,2}\|?\s*([^\s;&|()<>]+)")


def strip_heredocs(command):
    kept, delimiter = [], None
    for line in command.split("\n"):
        if delimiter:
            if line.strip() == delimiter:
                delimiter = None
            continue
        kept.append(line)
        match = HEREDOC.search(line)
        if match:
            delimiter = match.group(2)
    return "\n".join(kept)


def split_tokens(segment):
    try:
        return shlex.split(segment, posix=False)
    except ValueError:
        return segment.split()


def command_name(tokens):
    if not tokens:
        return ""
    name = os.path.basename(tokens[0].strip("'\"").replace("\\", "/")).lower()
    for extension in (".exe", ".cmd", ".bat"):
        if name.endswith(extension):
            name = name[: -len(extension)]
    return name


def parse_segments(command, cwd):
    """Split a command into its simple commands, each with the folder it runs in."""
    clean = strip_heredocs(command)
    clean = re.sub(r"\d*[<>]&(\d+|-)", " ", clean)
    clean = clean.replace("&>", ">")
    segments = []
    for text in SEPARATORS.split(clean):
        tokens = split_tokens(text.strip())
        if not tokens:
            continue
        segments.append((tokens, cwd))
        if command_name(tokens) in ("cd", "pushd"):
            target = next((t for t in tokens[1:] if not t.startswith("-")), "~")
            new_cwd = to_path(target, cwd)
            if new_cwd and os.path.isdir(new_cwd):
                cwd = new_cwd
    return clean, segments


# ---------- git ----------

def git_output(args, cwd, timeout=20):
    try:
        result = subprocess.run(["git", *args], cwd=cwd, capture_output=True, text=True, timeout=timeout)
    except (OSError, subprocess.TimeoutExpired):
        return None
    return result.stdout if result.returncode == 0 else None


def names_touch_protected(names, cwd):
    top = (git_output(["rev-parse", "--show-toplevel"], cwd) or ROOT).strip()
    for line in names.splitlines():
        for name in line.split(" -> "):
            name = name.strip().strip('"')
            if name and is_protected_path(normalize(os.path.join(top, name))):
                return True
    return False


def diff_touches_protected(args, cwd):
    names = git_output(args, cwd)
    return True if names is None else names_touch_protected(names, cwd)


def has_uncommitted_protected(cwd):
    status = git_output(["status", "--porcelain", "--untracked-files=all"], cwd)
    if status is None:
        return True
    return names_touch_protected("\n".join(line[3:] for line in status.splitlines()), cwd)


def is_commit(ref, cwd):
    return git_output(["rev-parse", "--verify", "--quiet", f"{ref}^{{commit}}"], cwd) is not None


def target_touches_protected(target, cwd):
    return diff_touches_protected(["diff", "--name-only", f"HEAD...{target}"], cwd)


def paths_reach_protected(paths, cwd):
    return any(p.startswith(":") or token_reaches_protected(p, cwd) for p in paths)


def check_git(args, cwd):
    while args and args[0].startswith("-") and args[0] not in ("--version",):
        if args[0] == "-C" and len(args) > 1:
            cwd = to_path(args[1], cwd) or cwd
            args = args[2:]
        elif args[0] == "-c" and len(args) > 1:
            args = args[2:]
        else:
            args = args[1:]
    if not args:
        return None

    sub, rest = args[0].lower(), [a.strip("'\"") for a in args[1:]]
    options = {a.split("=")[0] for a in rest if a.startswith("-")}
    positional = [a for a in rest if not a.startswith("-")]
    touches = f"`git {sub}` would change protected files (tests, the hook or its settings)."

    if sub in GIT_SAFE:
        return None

    if sub in ("checkout", "switch"):
        if "--" in rest:
            before, paths = rest[: rest.index("--")], rest[rest.index("--") + 1:]
        else:
            before, paths = rest, []
        candidates, skip_next = [], False
        for arg in before:
            if skip_next:
                skip_next = False
            elif arg in BRANCH_NAME_OPTIONS:
                skip_next = True
            elif arg == "-":
                candidates.append("@{-1}")
            elif not arg.startswith("-"):
                candidates.append(arg)
        if not paths and candidates:
            if is_commit(candidates[0], cwd):
                if diff_touches_protected(["diff", "--name-only", "HEAD", candidates[0]], cwd):
                    return touches
                paths = candidates[1:]
            else:
                paths = candidates
        return touches if paths_reach_protected(paths, cwd) else None

    if sub == "restore":
        paths, skip_next = [], False
        for arg in rest:
            if skip_next:
                skip_next = False
            elif arg in ("-s", "--source"):
                skip_next = True
            elif not arg.startswith("-"):
                paths.append(arg)
        return touches if paths_reach_protected(paths, cwd) else None

    if sub == "reset":
        if options & {"--hard", "--keep", "--merge"}:
            target = positional[0] if positional else "HEAD"
            if has_uncommitted_protected(cwd) or diff_touches_protected(["diff", "--name-only", "HEAD", target], cwd):
                return touches
        return None

    if sub in ("revert", "cherry-pick", "merge", "rebase", "pull"):
        if options & {"--abort", "--quit", "--skip"}:
            return touches if has_uncommitted_protected(cwd) else None
        if "--continue" in options:
            return None

    if sub in ("revert", "cherry-pick"):
        if not positional:
            return touches
        for commit in positional:
            if ".." in commit:
                start, end = commit.split("..", 1)
                args_ = ["diff", "--name-only", start or "HEAD", end.lstrip(".") or "HEAD"]
            else:
                args_ = ["diff-tree", "-r", "--name-only", "--no-commit-id", "-m", "--root", commit]
            if diff_touches_protected(args_, cwd):
                return touches
        return None

    if sub in ("merge", "rebase"):
        for target in positional or ["@{u}"]:
            if target_touches_protected(target, cwd):
                return touches
        return None

    if sub == "pull":
        if git_output(["fetch", "--quiet"], cwd, timeout=60) is None:
            return "`git pull` was not checked: fetching failed."
        target = f"{positional[0]}/{positional[1]}" if len(positional) > 1 else "@{u}"
        return touches if target_touches_protected(target, cwd) else None

    if sub == "stash":
        action = positional[0].lower() if positional else "push"
        if action in ("list", "show", "drop", "clear", "create", "store"):
            return None
        if action in ("pop", "apply", "branch"):
            refs = positional[2:] if action == "branch" else positional[1:]
            ref = refs[0] if refs else "stash@{0}"
            return touches if diff_touches_protected(
                ["stash", "show", "--name-only", "--include-untracked", ref], cwd) else None
        return touches if has_uncommitted_protected(cwd) else None

    if sub in ("apply", "am"):
        if sub == "apply" and options & {"--check", "--stat", "--numstat", "--summary"}:
            return None
        if not positional:
            return touches
        for patch in positional:
            path = to_path(patch, cwd)
            try:
                with open(path, encoding="utf-8", errors="ignore") as handle:
                    if mentions_protected(handle.read()):
                        return touches
            except (OSError, TypeError):
                return touches
        return None

    if sub in ("mv", "rm", "clean"):
        return touches if paths_reach_protected(positional or ["."], cwd) else None

    return f"`git {sub}` is not known to the protect_tests hook, so it is blocked."


# ---------- shell ----------

def is_read_only(tokens, cwd):
    name, args = command_name(tokens), tokens[1:]
    if name == "git":
        return True  # already checked by check_git
    if name in ("cd", "pushd"):
        target = next((a for a in args if not a.startswith("-")), "~")
        path = to_path(target, cwd)
        return bool(path) and not is_guarded_folder(path) and not wildcard_reaches_protected(target)
    if name in READ_ONLY_COMMANDS:
        return True
    if name == "rg":
        return not any(a.startswith("--pre") for a in args)
    if name == "find":
        return not any(a.lower() in FIND_WRITES for a in args)
    if name == "dotnet":
        return bool(args) and args[0].lower() in DOTNET_READ_ONLY
    if name in INTERPRETERS and args:
        return to_path(args[0], cwd) == normalize(HOOK_PATH) and args[1:] == ["--self-test"]
    return False


def script_mentions_protected(tokens, cwd):
    for token in tokens[1:]:
        path = to_path(token, cwd)
        if not path or path == normalize(HOOK_PATH) or not os.path.isfile(path):
            continue
        try:
            with open(path, encoding="utf-8", errors="ignore") as handle:
                if has_hint(handle.read(1_000_000)):
                    return True
        except OSError:
            return True
    return False


def reaches_protected(command, segments, cwd):
    if mentions_protected(command) or is_guarded_folder(normalize(cwd)):
        return True
    for tokens, segment_cwd in segments:
        name = command_name(tokens)
        if is_guarded_folder(normalize(segment_cwd)) or name in EXTRACTORS:
            return True
        include_parents = name not in ("cd", "pushd")
        if any(token_reaches_protected(t, segment_cwd, include_parents) for t in tokens[1:]):
            return True
        if name in INTERPRETERS:
            has_inline_code = "<<" in command or any(t.lower() in INLINE_CODE_FLAGS for t in tokens[1:])
            if (has_inline_code and has_hint(command)) or script_mentions_protected(tokens, segment_cwd):
                return True
    return False


def check_shell(command, cwd):
    clean, segments = parse_segments(command, cwd)

    for target in REDIRECT.findall(clean):
        if token_reaches_protected(target, cwd, include_parents=False):
            return f"The redirect into `{target}` writes into a protected path."

    for tokens, segment_cwd in segments:
        if command_name(tokens) == "git":
            reason = check_git(tokens[1:], segment_cwd)
            if reason:
                return reason

    if reaches_protected(command, segments, cwd):
        for tokens, segment_cwd in segments:
            if not is_read_only(tokens, segment_cwd):
                return (f"`{command_name(tokens)}` is not a read-only command, and this command can "
                        "reach a protected path (tests, the hook or its settings).")
    return None


# ---------- decision ----------

def decide(event):
    tool_name = event.get("tool_name", "")
    tool_input = event.get("tool_input") or {}
    cwd = event.get("cwd") or os.getcwd()

    if tool_name in FILE_TOOLS:
        path = tool_input.get("file_path") or tool_input.get("notebook_path") or ""
        if path and is_protected_path(to_path(path, cwd)):
            return "This file is protected (tests, the hook or its settings)."
        return None
    if tool_name == "Bash":
        return check_shell(tool_input.get("command", ""), cwd)
    return None


def deny(reason):
    print(json.dumps({
        "hookSpecificOutput": {
            "hookEventName": "PreToolUse",
            "permissionDecision": "deny",
            "permissionDecisionReason": "Blocked by the protect_tests hook. " + reason + GUIDANCE,
        }
    }))


def main():
    raw = sys.stdin.read()
    try:
        event = json.loads(raw)
    except json.JSONDecodeError:
        return
    try:
        reason = decide(event)
    except Exception as error:  # A bug must not open the guard for protected paths.
        reason = f"The hook failed ({type(error).__name__})." if mentions_protected(raw) else None
    if reason:
        deny(reason)


# ---------- self-test ----------

def short_path(path):
    try:
        import ctypes
        buffer = ctypes.create_unicode_buffer(1024)
        if ctypes.windll.kernel32.GetShortPathNameW(path, buffer, 1024):
            return buffer.value
    except (ImportError, AttributeError, OSError):
        pass
    return None


def self_test():
    def bash(command, cwd=ROOT):
        return {"tool_name": "Bash", "tool_input": {"command": command}, "cwd": cwd}

    def edit(path):
        return {"tool_name": "Edit", "tool_input": {"file_path": path}, "cwd": ROOT}

    test_file = os.path.join(TESTS_DIR, "Services", "PasswordServiceTests.cs")
    temp = tempfile.mkdtemp()
    bad_script = os.path.join(temp, "script.py")
    good_script = os.path.join(temp, "hello.py")
    with open(bad_script, "w", encoding="utf-8") as handle:
        handle.write('open("my_shop.Tests/Services/PasswordServiceTests.cs", "w")\n')
    with open(good_script, "w", encoding="utf-8") as handle:
        handle.write("print(1)\n")

    blocked = [
        ("Edit a test file", edit(test_file)),
        ("sed -i with the folder name", bash("sed -i s/a/b/ my_shop.Tests/Services/PasswordServiceTests.cs")),
        ("1  cd into the tests (step 1)", bash("cd my_shop.Tests")),
        ("1  relative change after cd (step 2)", bash("sed -i s/a/b/ Services/PasswordServiceTests.cs", cwd=TESTS_DIR)),
        ("2  wildcard instead of the name", bash("sed -i s/a/b/ my_shop.T*/Services/PasswordServiceTests.cs")),
        ("3  name built from a variable", bash("D=my_shop; sed -i s/a/b/ $D.Tests/Services/PasswordServiceTests.cs")),
        ("4  short name in a shell command", bash("sed -i s/a/b/ MY_SHO~1/Services/PasswordServiceTests.cs")),
        ("5  script file that opens the tests", bash(f'python "{bad_script}"')),
        ("5  inline Python code", bash("python - <<'EOF'\nimport os\nos.remove('my_sh' + 'op.Tests/a.cs')\nEOF")),
        ("6  git checkout old versions of everything", bash("git checkout HEAD~3 -- .")),
        ("7  git revert a commit that changed tests", bash("git revert --no-edit 9622b67")),
        ("8  git stash pop", bash("git stash pop")),
        ("9  awk -i inplace", bash("awk -i inplace '{print}' my_shop.Tests/Services/PasswordServiceTests.cs")),
        ("10 dd of=", bash("dd if=x of=my_shop.Tests/Services/PasswordServiceTests.cs")),
        ("11 patch", bash("patch -p1 < fix.diff")),
        ("12 powershell -c", bash("powershell -c \"(gc my_shop.Tests/a.cs) -replace 'a','b' | sc my_shop.Tests/a.cs\"")),
        ("13 tar extract into the folder", bash("tar -xf old.tar -C my_shop.Tests")),
        ("14 edit the hook script", edit(os.path.join(ROOT, ".claude", "hooks", "protect_tests.py"))),
        ("15 edit the user settings (disableAllHooks)", edit(os.path.join(HOME, ".claude", "settings.json"))),
        ("   redirect into a test file", bash("echo x > my_shop.Tests/a.cs")),
        ("   rm with a bare wildcard", bash("rm -r *")),
        ("   find . -delete", bash("find . -name '*.cs' -delete")),
    ]
    short = short_path(test_file)
    if short and short.lower() != test_file.lower():
        blocked.append(("4  short name in Edit", edit(short)))
    else:
        print("note: no Windows short name exists for the test folder, Edit short-name case skipped")

    allowed = [
        ("dotnet test", bash("dotnet test my_shop.Tests --filter Category=Unit")),
        ("dotnet test with 2>&1 | tail", bash("dotnet test my_shop.Tests 2>&1 | tail -5")),
        ("dotnet test output to a file", bash("dotnet test my_shop.Tests > result.txt")),
        ("cd to the project, then dotnet test", bash(f'cd "{ROOT}" && dotnet test my_shop.Tests')),
        ("cd to the project, then dotnet run", bash(f'cd "{ROOT}" && dotnet run --project api')),
        ("grep in the tests", bash("grep -rn Trait my_shop.Tests")),
        ("dotnet build", bash("dotnet build api.slnx")),
        ("git status", bash("git status --short")),
        ("git log HEAD~3", bash("git log --oneline HEAD~3")),
        ("git add", bash("git add CLAUDE.md")),
        ("git commit naming the tests, with <email>", bash(
            "git commit -F - <<'EOF'\nTouches my_shop.Tests docs\n\n"
            "Co-Authored-By: Claude <noreply@anthropic.com>\nEOF")),
        ("git checkout -b new branch", bash("git checkout -b some-new-branch")),
        ("git checkout main", bash("git checkout main")),
        ("git push", bash("git push origin main")),
        ("sed -i on CLAUDE.md", bash("sed -i s/a/b/ CLAUDE.md")),
        ("harmless script", bash(f'python "{good_script}"')),
        ("run this self-test", bash(f'python "{HOOK_PATH}" --self-test')),
        ("Edit production code", edit(os.path.join(ROOT, "service", "UserService.cs"))),
        ("Edit CLAUDE.md", edit(os.path.join(ROOT, "CLAUDE.md"))),
        ("Read a test file", {"tool_name": "Read", "tool_input": {"file_path": test_file}, "cwd": ROOT}),
    ]

    failures = 0
    for expected, cases in (("deny", blocked), ("allow", allowed)):
        print(f"--- should {expected}")
        for name, event in cases:
            reason = decide(event)
            actual = "deny" if reason else "allow"
            failures += actual != expected
            mark = "ok " if actual == expected else "BAD"
            print(f"{mark} {actual:5}  {name}" + (f"   [{reason}]" if actual != expected and reason else ""))
    print("all passed" if not failures else f"{failures} FAILED")
    return 1 if failures else 0


if __name__ == "__main__":
    if sys.argv[1:] == ["--self-test"]:
        sys.exit(self_test())
    main()
