# Accounts

Signing in is optional. The app works fully signed out; an account is what cross-device sync (Free) hangs off.
Sign-in is an emailed 6-digit code through Supabase Auth (see [supabase.md](./supabase.md) for the client and where
tokens live).

## The account card

Settings → Account, hidden when the build has no Supabase project (`SupabaseOptions.IsConfigured` is false):

- **Signed out:** email → **Send code** → the 6-digit code → **Sign in**. A pasted `123 456` or "Your code: 123456"
  still counts (`AccountViewModel.NormalizeCode`). Enter submits either box; the boxes turn read-only (not disabled,
  so focus stays) while a call runs. "Send a new code" waits 30 s after each code. Errors are localized (not an
  email, wrong or expired code, rate limited, can't reach the server) and announced to screen readers, also when one
  error replaces another.
- **Signed in:** the email, **Sign out**, the sync row (its status, "Last synced 5 minutes ago", "Offline — will retry",
  ..., and **Sync now**, see [sync.md](./sync.md)), and **Delete account**.

Progress and errors show under the cards, so a call that fails while signed in (a sign-out that couldn't sync, a delete
that couldn't reach the server) is visible too.

The card is `AccountViewModel` (Core), exposed as `SettingsViewModel.Account`. The flow behind it is `AccountService`.

## Whose rows you see

Every syncable row carries `UserId`: null for rows made signed out, the account's id otherwise. The repositories read
and stamp through `IUserScope`, whose live implementation is `UserScope`. Only `AccountService` switches it, and every
switch runs in this order:

1. Pending personalization writes are flushed, so they land in the account that made them.
2. `UserScope.Set(userId)` and, in the same breath, `DataChangeAnnouncer.InvalidateCaches()`: from here on the
   repositories and the enrollment and catalog caches only know that account's rows, so a cross or a note saved
   meanwhile can't reach the previous account's.
3. `IEntitlementService.SetUserAsync(userId)`: the store's user and the per-account Pro cache follow. Bounded to 10 s
   (`AccountService.StoreUserTimeout`; RevenueCat's login/logout has its own 10 s bound) so a store that never
   answers can't hold the switch.
4. `DataChangeAnnouncer.Announce()`: one `DataChangedMessage`. Pages reload (Today, Calendar, History, Reminders,
   program detail), `SyncedPersonalization` re-reads the marker color, cross-off style and units (a key the new
   account has no value for falls back to the default, never the previous account's), and `ReminderCoordinator`
   re-plans for the account. Open notes and results dialogs close unsaved.

The program Calendar shows (`SelectedEnrollmentId`) is remembered per account on each device.

At startup `AccountService.RestoreAsync` runs before anything loads, so the first page already reads the right rows
(scope and store user only: nothing to announce yet).

A session the server revokes (a dead refresh token) raises `SessionChanged`; `AccountService` switches back to
signed out on the UI thread. One that arrives during a sign-in or sign-out is applied as soon as that finishes.

## Bringing local progress in

Whenever a sign-in finds signed-out progress on the device, the app offers it, with a count:
"Bring 2 programs, 23 crossed workouts and 4 other entries into this account?" (programs are enrollments, crossed
workouts are completions, other entries are bonus workouts, notes, results, reminders, schedule shifts and custom
programs; settings never count, every install has some).

- **Yes:** `ILocalDataClaim.ClaimAsync` gives every live signed-out row of every synced table to the account in one
  transaction and sets `DeviceId`. Rows get `UpdatedAt` bumped (whole microseconds, always after the row's own stamp)
  so the next push sends them; **settings keep their own `UpdatedAt`**, so the account's settings from other devices,
  being newer, win.
- **No:** the rows stay signed-out rows. They are hidden while signed in, come back after signing out, and are
  offered again at the next sign-in.

If the claim fails, the sign-in is undone and the claim's error is the one reported.

Accounts never mix: rows claimed by Alice keep her id, so Bob signing in on the same device sees none of them, is not
offered them, and can never upload them.

## Signing out

Nothing local is deleted. If `ISyncStatus.HasUnsyncedChangesAsync()` says some changes haven't reached the account,
the app asks first: **Sync now** (signs out once everything went up), **Sign out anyway** or **Cancel**. After sign-out the scope is signed out again and the signed-out rows are back.

## Deleting the account

Settings → Account → **Delete account**, after a confirmation (Cancel is the default button) that says what goes: the
account and everything synced to it, from the server and this device; the other devices will be signed out (within an
hour, or when they next go online). It also says a store subscription isn't cancelled by this and has to be cancelled
in the store. App Store guideline 5.1.1(v) and Google Play both require deletion from inside an app that creates
accounts. One confirmation, no re-authentication: neither store asks for one.

`AccountService.DeleteAccountAsync`:

1. The account id goes into the pending-purge list (`AccountService.PendingPurgeKey` in preferences) **before** the
   server call, so a kill or a lost response can't leave its rows behind.
2. `POST /rest/v1/rpc/delete_my_account` as the user. The function deletes the caller's `auth.users` row and every
   synced table's rows go with it (`on delete cascade`); see [supabase.md](./supabase.md#deleting-an-account). If the
   server answers with an error, the transaction rolled back: the id leaves the list, **nothing local is touched** and
   the error shows on the card. If no answer came (offline, timeout, 502/503/504), it may or may not have been deleted:
   the id stays in the list and the error shows.
3. The session is cleared locally (`ISupabaseAuth.ForgetSessionAsync`, no network logout: the session died with the
   account).
4. The usual switch to signed out (above): pending personalization is flushed into the account, then the scope moves,
   so nothing can write to the deleted account any more.
5. The purge: `ILocalDataClaim.DeleteAccountRowsAsync` deletes, in one transaction, every row of that account in every
   synced table (tombstones too) and its pull cursors in `sync_state`; then the id leaves the list. Signed-out rows and
   other accounts' rows stay. A failure is logged, not shown (the account is gone and its rows are invisible to every
   other account) and retried.

The purge runs for every listed id that isn't the signed-in account, at startup (`RestoreAsync`) and after every
account switch. So:

- **Killed after the server deleted:** the next start purges (or, if the dead session was still saved, the purge runs
  once that session ends, which its first refresh does).
- **Answer lost:** the dead session ends at its next refresh and the purge follows. If instead a refresh **succeeds**,
  the account exists after all and its id leaves the list.
- **Deleted on another device:** a refresh this device's session gets rejected with `user_not_found`
  (`ISupabaseAuth.EndReason`) lists the account, so its rows go too. Any other rejection (a revoked session) keeps
  them.

Not removed: the few per-account preference keys (last synced time, the Pro cache, the selected program), keyed by an id
that never comes back.

The debug **Simulate sign-in** server deletes the simulated account's rows from its in-memory tables, so the flow can be
tried without a hosted project.

## Trying it without a Supabase project

Debug builds have **Settings → Debugging → Simulate sign-in**. It swaps in `DebugSupabaseAuth`, a fake account server:
any email, code `123456`; the same email is always the same account. Emails starting with `ratelimit` or `offline`
fake those failures. The simulated session survives a restart, so restoring at startup can be tried too. Switching it
signs out first.

## Session ended

When the server ends the session (a revoked refresh token), the app drops to signed out and the Settings account card
shows "Your session ended. Sign in again to keep syncing." (`AccountService.SessionEnded`). It clears on the next
sign-in or when dismissed. A sign-out you start yourself never sets it.
