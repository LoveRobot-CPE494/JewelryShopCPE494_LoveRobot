---
name: vr-pr
description: Fetch a GitHub PR, check out its branch in the main folder, and write the human's VR test checklist for the Quest headset. Use on "vr-pr", "เทส pr", or when the user names a PR to try on VR.
---

# VR PR

Bring one PR onto the user's machine and tell them exactly what to try in the headset. The
human tests; Claude reads, checks out, and fixes what the test turns up.

Repo: `LoveRobot-CPE494/JewelryShopCPE494_LoveRobot` (`<REPO>`). The PR id is its number
(`vr-pr 480` means `#480`); with none, list open PRs and ask which.

## 1. Read the PR

```
gh pr view <n> --repo <REPO> --json number,title,body,headRefName,labels,closingIssuesReferences,state
gh pr diff <n> --repo <REPO>
```

Read every linked issue (`Closes #N` / `Refs #N`) with comments: its acceptance criteria are the
source of the checklist. Done when every changed file and every linked criterion is accounted for.

## 2. Check out

Look at `git status` first. The tree often holds unrelated edits (e.g. `ProjectSettings.asset`,
build profiles): when they would block the switch, ask before stashing them. Then:

```
git fetch origin
gh pr checkout <n>
```

Unity is usually open on this folder: after the switch, wait for the reload and read the Console
through Unity MCP. Done when it compiles with no errors, or the errors are reported to the user.

## 3. Write the VR checklist

In chat, in the user's language. Only what a person in the headset can see or do:

- **Setup**: scene to open, Build and Run vs Play Mode over Link, anything to wire first.
- **Steps**: numbered actions with the exact controller input (button, trigger, hold time), each
  with its **expected** result.
- **Regression**: nearby behaviour the diff touches that should still work.
- **Not testable in VR**: pure logic, Dobot/UNO parts (Robot pen: humans only), Editor-only
  changes. Say how those are covered instead (tests, read the code).

Done when every acceptance criterion maps to at least one step or to the not-testable list.

## 4. After the test

- **Bug found**: fix it on the PR branch, commit, push (updates the PR), and give the steps to
  re-test. Repeat until the user says it passes.
- **User says it passes and will merge**:
  - Nothing was changed in this session → no `code-review`. Hand back the PR link to merge.
  - Fixes were pushed → run `code-review` **once**, on the PR's diff, now. Fix its findings, push,
    then hand back the PR link to merge.

`code-review` runs only at that merge OK, and only when this session changed the PR.
