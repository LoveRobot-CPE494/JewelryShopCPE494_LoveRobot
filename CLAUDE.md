# JewelryShopCPE494_LoveRobot

Monorepo: `Unity/JewelryShop/` (Meta Quest 3, C#), `Dobot/` (PC orchestrator, Python, MG400),
`UNO/` (Arduino UNO firmware). Brief in `Docs/brief/`, decisions in `Docs/adr/`.

## The pipeline

**Entry gate:** begin every non-trivial piece of work at stage 1, before `to-spec`; grilling
emits the ADRs and glossary terms the later stages consume. Skip stages only for a trivial or
mechanical change, and say so when you do.

| # | Stage | Skill | Output |
|---|---|---|---|
| 1 | Sharpen the idea | `grill-with-docs` (or `grill-me` when no doc trail is wanted) | decisions, `GLOSSARY.md` terms, ADRs in `Docs/adr/` |
| 2 | Write the spec | `to-spec` | a `NNN spec: …` issue |
| 3 | Split into tickets | `to-tickets` | `NNN-MM ticket: …` issues with `blocked_by` edges, `ready-for-agent` + one `area:` label |
| 4 | Implement | `grab-ticket` (never `implement` / `implement-spec` here) | local changes from a Role sub-agent |
| 5 | Confirm the PR | `code-review` | Run once after the user says the work is okay, before confirming/updating the PR; fix findings and re-review only when a material follow-up change needs it |

Keep stages 1–3 in one context window; `/clear` between tickets at stage 4.

**Run `code-review` once at the PR confirmation step, after the user says the work is okay.** Do not repeat it during implementation or after small changes. If the user requests changes after a review, review the new diff once before the next confirmation.

## Roles

A **Role** is a subagent in `.claude/agents/` (the only list), named
`<scope>-<function>-<focus>`; its **Level** (Haiku / Sonnet / Opus) is chosen at dispatch.
`pick-role` recommends one, `grab-ticket` dispatches it. Every `Agent` dispatch passes
`effort: medium`.

## The three pens

- **Language:** GitHub artifacts (issues, branch names, commit messages, PR titles and bodies) are
  in English. Chat replies are in English unless the user asks for Thai.
- **GitHub pen:** the main session branches, adds, commits, pushes and opens the PR itself.
  **Humans check the PR and press merge**; hand back the PR link and what to check. Nothing is
  pushed to `main` directly. Issues are created or edited only when the user asks.
  Every issue and PR carries its labels from the moment it is created: PR labels below, issue labels
  in `Docs/agents/issue-tracker.md`.
  **Ship:** after the user confirms the work is okay and `code-review` is clean, write the commit message to `.git/COMMIT_MSG` and the
  `pr`-skill body to `.git/PR_BODY.md`, then run:
  `git fetch origin`, `git switch -c <branch> origin/main` (local `main` is often stale; skip
  when already on this change's branch),
  `git add` naming each file of this change (the tree often holds unrelated edits),
  `git commit -F .git/COMMIT_MSG`, `git push -u origin <branch>`,
  `gh pr create --base main --title '<title>' --label '<labels>' --body-file .git/PR_BODY.md`
  (single quotes: PowerShell expands `$` and mangles `"` inside double quotes).
  When the branch already has an open PR, pushing updates it. Force-pushing and deleting a branch
  need the user's yes first. Labels,
  comma-separated: one of `bug` / `enhancement` / `documentation`, plus every `area:` label
  (`area:unity`, `area:dobot`, `area:uno`) whose folder the change touches, plus the change's
  `feature:` label(s) (list in `Docs/agents/issue-tracker.md`).
- **Editor pen:** when the user says to use MCP, the main session wires Inspector and prefab
  references through Unity MCP, reads each one back, and lists them. For any other Editor work
  (models, creating or placing objects), ask first whether Claude or the human does it. Without
  that go-ahead it is a human task. The main session then saves the scenes and prefabs it changed:
  if a scene already had unsaved edits before it started, it asks first. Humans check the result in
  the Editor and the PR ([ADR-0014](Docs/adr/0014-claude-rough-layout-via-unity-mcp.md)).
- **Robot pen (humans only):** running code against the real MG400 or a real Arduino.

Role sub-agents hold no pen: they edit code, logic, and tests locally, author seams with safe
fallbacks, and report pen work back. The main session does what its pens allow and hands the rest
to the human as explicit tasks.

## Unity MCP

The official Unity MCP (`unity-mcp`, from `com.unity.ai.assistant`) is configured at user scope.
Use it to read the Console, check compilation, and run tests while the Editor is open
(see `Docs/unity/TESTING.md`). Changing the scene through it
follows the Editor pen above.

For VRoid Studio animation extraction, follow [the runbook](Docs/unity/VROID_ANIMATION_EXTRACTION.md).

## Agent skills

### Issue tracker

GitHub Issues on `LoveRobot-CPE494/JewelryShopCPE494_LoveRobot`, via `gh`. See `Docs/agents/issue-tracker.md`.

### Triage labels

The five default labels (`needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`). See `Docs/agents/triage-labels.md`.

### Domain docs

Single-context: `GLOSSARY.md` at the root and `Docs/adr/`. See `Docs/agents/domain.md`.
