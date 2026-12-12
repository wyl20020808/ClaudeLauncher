# Claude Launcher Guide

macOS 1.9.5 · Build 46 · December 12, 2026

The launcher manages several Claude accounts on one Mac. This guide covers the four core things. Everything stays on your Mac, and nothing is sent to Claude.

## Starting accounts and protecting sign-in

![Instances page: one card per account](guide-instances.en.jpg)

- Click the card of an account that isn't running, or click + New instance for the next free number, up to 10. Check the number and local proxy settings, then confirm. Cancel is the default. The settings alone can't tell you whether your proxy works.
- If a storage isolation check fails, review the account number and the affected items. Choose Continue Launch for this attempt only, or Cancel to stop. Launching with shared data can open the wrong account, sign you out or fail. The launcher never repairs or deletes these files for you. If the risk changes, confirm again.
- If the account is still stopped after a failed launch, its card shows the reason. Choose Retry launch and confirm the account again. While macOS is still processing a request, the launcher waits for the result.
- **Several signed-in accounts can run together.** Their cards show status only. Use the Dock or Claude itself to switch windows, restore them or quit. Quitting the launcher leaves Claude running.
- Checks and confirmation must finish within 35 seconds of selecting an account. If processes change, process identification fails or you hide the main window, the launcher discards unsent requests. After sending a request, it allows another 35 seconds to verify the window. The launcher won't retry automatically.
- The rings show 5-hour and weekly usage with a local reset countdown. When only weekly usage is available and there's no recent 5-hour reading, the 5-hour ring shows an estimate of 0%. Hover for details. If Claude doesn't expose the relevant accessibility controls, new readings may be unavailable.
- To delete an account after quitting it, use the ··· menu and confirm moving it to the Trash. You can't delete the default account, 01.

You can choose login protection when creating an account. To sign in again, choose Sign in / re-sign-in protection… from the card's ··· menu. If another account is busy, you can wait until later. Before entering protection, save your work, quit other instances yourself and wait for checks, launches and syncs to finish. The launcher won't quit other accounts for you.

Entering protection leaves the selected account as it is. If it isn't running, click its card and confirm to start it. During protection only that account can start through the launcher. Usage is hidden, and project opening, handoffs and session sync are paused. Complete one browser sign-in at a time. Another instance opened outside the launcher could still receive the browser callback. If a warning appears, pause sign-in and check which windows and accounts are open.

After verifying your identity or canceling sign-in in the browser, click End login protection and confirm. Saved protection survives a launcher restart. If you see a save error, finish or cancel sign-in before quitting the launcher. To start another account afterward, select it again.

## Projects: one list for all accounts

![Projects page: add folders, import and sync sessions](guide-projects.en.jpg)

- **Add folder**: put the project folders you use into the list.
- **Detect & import**: find folders from each account's local records. It doesn't read conversations or change account data.
- Choose an account that isn't running and confirm the launch. Use the copied path to select the folder in Claude. If the account is already running, copy the path yourself. Canceling or failing a check leaves the clipboard and Finder untouched.

Take turns on a shared project, because the launcher can't detect simultaneous edits. Removing a project from the list doesn't delete files.

## Sync sessions: continue on another account

When an account is running out of quota, you can take a session to another account.

- On the Projects page, click Sync Session…, tick the sessions and pick a target account. Keep the target closed until the sync finishes. Sync is unavailable during login protection.
- The launcher writes a cleaned copy with no account details, and the two never merge. For a session synced before, the newest version wins: when it changed, it replaces the old version on the other side, and the old version goes to the Trash. That side then holds cleaned content only.
- Open the target account. The session appears in the sidebar, with "Synced" and the time after its title. You send the first message yourself.
- After syncing, you can copy the grouping instructions separately or confirm a launch to prefill them. If the account is running or the instructions are too long, use the copy option. Check the target and the instructions yourself before sending.

## Recent sessions: what changed lately, synced in two clicks

![Recent sessions page](guide-recent.en.jpg)

- Recent sessions lists unarchived sessions from projects on the shared list across accounts, newest first. Ten per page, or click Show all.
- Each row shows the title, account, project and time. A synced session is listed once, as its newest copy; the row says which other accounts are synced or hold an older version.
- Click Sync to… on a row and pick a target account to open the same preview as the sync window. Nothing is written until you confirm. The source, accounts already up to date and running accounts can't be picked.
- The list refreshes when you open the page, click Refresh or finish a sync from this page. It reads the same fields as the sync window and keeps nothing on disk. When the launcher reopens on this page it shows Load recent sessions and waits for your click.

## See it again

In Settings → About → Tutorial, click Tutorial to replay the tour or come back to this guide.
