# Show Up — Community (design)

**Date:** 2026-12-11 · **Status:** draft for Martin's review · **Issue:** #23 · **Plan:** 6, Task H (design only, no code)

## Intent

The paper calendar on the fridge works partly because other people in the house can see it. Community is that
second pair of eyes: one or a few people you chose, who can see whether you showed up today, and can tell you
"nice" or "come on" without either of you typing a word.

It is **accountability, not a social network.** Nobody you didn't invite can see anything. There is no feed, no
profile, no follower count, no leaderboard, and in the first version nothing a user writes ever reaches another
user.

## Goals

- **Be seen showing up.** A buddy sees your running program, today's state (crossed, half done, open, rest) and the
  last few weeks as a strip of crosses. Knowing that an empty box will be noticed is the whole mechanism.
- **Small encouragement, cheaply.** One tap to cheer a buddy's cross or nudge an open day, from a fixed set.
- **Private by default, opt-in per program.** Joining does nothing visible until you share a specific program with a
  specific buddy. Stopping is one tap and takes effect immediately on the server.
- **Free.** Accountability is never paywalled (product spec, Plan 6 global constraints).
- **Store-safe from day one.** Report, block, published rules and contact are in v1 even though v1 has no free text.
- **Gone when the account goes.** `delete_my_account()` (Task C, #95) removes every community row through the same
  `auth.users` cascade that removes synced rows.

## Non-goals (v1)

- Free-text messages, chat, comments, profile names, avatars, photos.
- Discovering people: no search, no "people doing Insanity near you", no contacts upload.
- Push notifications (phase 2), groups (phase 3).
- Sharing the drawn ink, notes, results, bonus workout titles or custom program names.
- Anything on WebAssembly or Desktop Skia that needs background delivery.

## Anti-goals

- **A feed, likes or a public profile.** Apple's age-rating questionnaire now treats "a social feed or similar
  discovery method" as a social media capability (13+, a Social Media content descriptor and Screen Time's Social Media
  Time Allowance category) [A2][A3]. We never want that.
- **Leaderboards and challenges.** Comparison invites cheating and overtraining; App Store 1.4.5 forbids urging
  "challenges" that risk physical harm [A1]. No streak wagers, no "do a double day".
- **Strangers.** Every connection starts with a code someone handed you. Apple 1.2 lists "random or anonymous chat"
  among apps that don't belong on the store [A1].
- **Health data as a growth engine.** No sharing outside the user's explicit choice, no analytics on it [A1 5.1.3].
- **Nagging.** A nudge on a rest day, at night, or the fifth one today is a bug.

## Approaches considered

| | Approach | Accountability | Build and run cost | Store and abuse surface |
|---|---|---|---|---|
| ✅ **A** | **Accountability buddy by invite code.** 1:1, mutual, opt-in per program. Up to 5 buddies, each a separate pair. | Highest: a known person, both directions. | Smallest: ~8 tables, ~12 RPCs, one Core service, two pages. | Smallest: no discovery, no free text, 1:1 interaction (Google needs block; we have it). |
| ⏳ **B** | **Small private groups on the same program.** Invite-only circles of 3–8, e.g. "Insanity from 5 Jan". | High for cohorts that start together; diluted in big groups ("someone else will cheer"). | Medium: roles (who can remove), group invite codes, group view, more notification fan-out. | Medium: block inside a group is harder (both stay; each is hidden from the other); a group name is free text unless we generate it. |
| ✗ **C** | **Public shared progress.** A public profile or link, optional feed or leaderboard. | Low per viewer, high reach. Marketing more than accountability. | High: public endpoints, abuse rate limits, takedowns, link revocation. | Full UGC regime (filtering, timely moderation), 13+ social media rating if there's a feed, health data in public. Against every anti-goal. |

**C, the safe half:** "share a picture of my calendar" through the OS share sheet needs no server, hosts nothing and
is not UGC for us (the user posts it wherever they like). It is not community; it is a separate small issue if
Martin wants it (open question 10).

### Recommendation

**Build A, on a model that already is B.** A buddy pair is a *circle* capped at 2 members. Groups (phase 3) are the same
tables with a cap of 8 and a role column, so v1 doesn't paint B into a corner. C is never built.

**Phases**

| Phase | Ships | Needs first |
|---|---|---|
| 0 | Prerequisites | hosted Supabase project live (#106), Task C delete account, Task G sync is Free, contact address in privacy and terms, the community rules page |
| **1 (v1)** | Buddies by invite code; per-program sharing; buddy card on Calendar and a buddy detail page; fixed cheers and nudges shown **in-app** on next open; leave, block, report; community rules accepted on joining; local nicknames | phase 0 |
| 2 | Push for cheers and nudges with quiet hours and server-held delivery; mute a buddy's nudges; reminder text "Petr will see it" | phase 1 used by real people for a few weeks; FCM, APNs and WNS credentials |
| 3 | Small private groups on the same program (cap 8), generated group labels, "start together" date | phase 1; evidence people want it (#23 comments, store reviews) |
| later, maybe | free-text messages | only with filtering, a moderation process Martin can staff, and a reason |

v1 is the smallest useful slice: a friend can see you didn't show up, and tell you so in one tap.

## The experience (v1)

1. **Settings → Community** (hidden without a Supabase project, like the account card; asks to sign in when signed
   out). First visit: what it is in three lines, the community rules (link), a minimum-age line, and **Join**.
   Joining records the accepted rules version (Google Play requires acceptance before contributing, and it can't be
   skippable [G2]).
2. **Add a buddy:** **Get a code** shows `7KQM-2XWP` with **Share** (OS share sheet: "Join me on Show Up: code
   7KQM-2XWP, valid 48 hours" plus the store link) and **Copy**. The other person: **I have a code** → types or pastes it.
   Single use, expires in 48 hours.
3. **Name them.** Both sides are asked "What do you call them?" The nickname is stored **only in your own account**
   (a synced setting `buddy-name:{memberId}`), never sent to the buddy. Default: "Buddy 1", "Buddy 2".
4. **Share a program:** right after pairing, and from each program's Calendar menu: "Share with…" a checkbox per
   buddy. Nothing is shared until you tick one. The share list shows exactly what the buddy will see (a preview card).
5. **The buddy card** sits in the Today panel on Calendar (Task F): one line per buddy with a shared program — nickname,
   program, today's state, streak, a cheer button. Tapping opens **Buddy detail**: the shared programs, a 28-day strip
   drawn with the *viewer's* marker style, "updated 10 minutes ago", and the actions (cheer, nudge, stop sharing,
   leave, block, report).
6. **Cheers arrive** in-app: the next time the recipient opens or resumes the app, a quiet InfoBar on Calendar: "Petr
   cheered your Plyometric Cardio Circuit." Dismissed by reading it.

### What a buddy sees

Exactly the columns of one `progress_snapshots` row per shared program, and nothing else:

| Shared | Not shared |
|---|---|
| program (catalog id → the viewer's localized name), track, tracking mode (Task E) | the drawn ink (`ink_json`): drawings are UGC and could be anything |
| day N of M, crossed vs due, current streak | notes, results, metric values |
| a strip of the last 28 days: crossed, partly crossed, rest, missed, open today, not started | bonus workouts and their free-text titles |
| finished or stopped, and when it was last updated | custom program names and sessions (shown as "Own schedule") |
| | exact times of crossing, late crosses, device ids, email, reminders |

The buddy only ever learns your opaque user id (a uuid), never the email. The strip is derived on your device by the
same `StatsCalculator` / `StreakCalculator` your History uses, so both of you see the same numbers.

Backfilled days (Task B) count in the totals and show in the strip as crossed with History's "added later" styling;
streaks follow Task E's rules (backfill never feeds a streak).

## Server: data model, RLS and RPCs

### Shape

- **Every community table references `auth.users (id) on delete cascade`** for each user column (or `set null` where
  the row must outlive one side, see `reports`). `delete_my_account()` needs no change.
- **Cross-user reads and every write except the snapshot go through RPCs.** Tables have RLS on with **owner-only
  read policies**; nobody can `select` another user's row directly. The RPCs are `SECURITY DEFINER`, `set
  search_path = ''`, `execute` granted to `authenticated` only, revoked from `public`/`anon`/`service_role`, and check
  `auth.uid()` themselves. This avoids self-referencing RLS on memberships (the usual infinite-recursion trap) and
  keeps the attack surface to a dozen functions, each with pgTAP tests.
- **No `DELETE` grants**, matching the existing invariant (`schema_security_test.sql`): removals happen inside RPCs.
  The tests' allow-list of definer functions in `public` (Task C adds `delete_my_account`) grows by these RPCs; the
  exact-table-list assertion grows by these tables. Supabase's advisor flags definer functions executable by
  `authenticated` as a warning (CI fails on errors only); each one gets a comment saying why it is safe.
- Helpers (`private.require_member`, `private.throttle`, `private.blocked_between`) live in `private`, are called
  only from definer RPCs (so they run as the owner) and need no grant.

### Tables (sketch)

```sql
-- Who joined, under which rules. Phase 2 adds the push columns.
create table public.community_members (
  user_id uuid primary key default auth.uid() references auth.users (id) on delete cascade,
  rules_version int not null,
  accepted_at timestamptz not null default now(),
  banned_at timestamptz,                                  -- set by Martin after a report
  time_zone text,                                         -- phase 2: IANA zone for quiet hours
  quiet_from smallint check (quiet_from between 0 and 1439),
  quiet_to smallint check (quiet_to between 0 and 1439)
);

-- A buddy pair is a circle of two; a group (phase 3) is the same thing with a larger cap.
create table public.circles (
  id uuid primary key default gen_random_uuid(),
  kind smallint not null default 0,                       -- 0 pair, 1 group (phase 3)
  max_members smallint not null default 2 check (max_members between 2 and 8),
  created_by uuid references auth.users (id) on delete set null,
  created_at timestamptz not null default now()
);

create table public.circle_members (
  circle_id uuid not null references public.circles (id) on delete cascade,
  user_id uuid not null references auth.users (id) on delete cascade,
  joined_at timestamptz not null default now(),
  primary key (circle_id, user_id)
);
create index circle_members_user_id_idx on public.circle_members (user_id);

-- Crockford base32 (no I, L, O, U): 8 chars, ~40 bits; single use, 48 hours.
create table public.circle_invites (
  code text primary key check (code ~ '^[0-9A-HJKMNP-TV-Z]{8}$'),
  circle_id uuid not null references public.circles (id) on delete cascade,
  created_by uuid not null references auth.users (id) on delete cascade,
  created_at timestamptz not null default now(),
  expires_at timestamptz not null default now() + interval '48 hours',
  used_by uuid references auth.users (id) on delete set null,
  used_at timestamptz
);

-- Opt-in per program per circle. No FK to enrollments: same rule as the synced tables.
create table public.shared_programs (
  enrollment_id uuid not null,
  circle_id uuid not null references public.circles (id) on delete cascade,
  user_id uuid not null references auth.users (id) on delete cascade,
  shared_at timestamptz not null default now(),
  primary key (enrollment_id, circle_id)
);

-- The only thing a buddy reads about your training. Written by the owner's device.
create table public.progress_snapshots (
  enrollment_id uuid primary key,
  user_id uuid not null default auth.uid() references auth.users (id) on delete cascade,
  program_id text,                        -- catalog id; null = a custom program (its name is never shared)
  track_id text,
  mode smallint,                          -- Task E: 0 lenient, 1 strict
  length_days int not null check (length_days between 1 and 3660),
  day_number int not null check (day_number >= 0),
  as_of_day_number int not null,          -- the owner's local date (DateOnly.DayNumber) when computed
  crossed_days int not null check (crossed_days >= 0),
  due_days int not null check (due_days >= 0),
  current_streak int not null check (current_streak >= 0),
  -- one char per day, oldest first, ending at as_of: x crossed, p partly, r rest, m missed, o open today, . not started
  recent text not null check (recent ~ '^[xprmo.]{0,28}$'),
  ended smallint,                         -- null running, 0 finished, 1 stopped
  updated_at timestamptz not null default now()
);

-- Fixed reactions only: 0 cheer, 1 high five (milestone), 2 nudge ("show up today?"), 3 "me too".
create table public.cheers (
  id uuid primary key default gen_random_uuid(),
  circle_id uuid not null references public.circles (id) on delete cascade,
  from_user uuid not null references auth.users (id) on delete cascade,
  to_user uuid not null references auth.users (id) on delete cascade,
  kind smallint not null check (kind between 0 and 3),
  enrollment_id uuid,
  created_at timestamptz not null default now(),
  seen_at timestamptz
);
create index cheers_to_user_idx on public.cheers (to_user, created_at desc);
create index cheers_pair_idx on public.cheers (from_user, to_user, created_at desc);

create table public.blocks (
  blocker_id uuid not null references auth.users (id) on delete cascade,
  blocked_id uuid not null references auth.users (id) on delete cascade,
  created_at timestamptz not null default now(),
  primary key (blocker_id, blocked_id),
  check (blocker_id <> blocked_id)
);

-- A report about a person (v1 has no content to report). Outlives the reporter's account, not the reported one's.
create table public.reports (
  id uuid primary key default gen_random_uuid(),
  reporter_id uuid references auth.users (id) on delete set null,
  reported_id uuid not null references auth.users (id) on delete cascade,
  circle_id uuid references public.circles (id) on delete set null,
  reason smallint not null check (reason between 0 and 3),  -- 0 too many nudges, 1 harassment, 2 impersonation, 3 other
  created_at timestamptz not null default now(),
  handled_at timestamptz,
  outcome smallint                                          -- 0 no action, 1 warned, 2 banned from community
);

-- Throttle bookkeeping (failed code attempts, invites created). Purged daily.
create table private.rate_events (
  user_id uuid not null references auth.users (id) on delete cascade,
  action text not null,
  at timestamptz not null default now()
);
create index rate_events_idx on private.rate_events (user_id, action, at);
```

### RLS (sketch)

```sql
-- Same for community_members, circle_members, shared_programs, blocks (blocker_id), circle_invites (created_by):
alter table public.shared_programs enable row level security;
create policy "shared_programs: owner can read" on public.shared_programs
  for select to authenticated using ((select auth.uid()) = user_id);
revoke all on table public.shared_programs from public, anon, authenticated, service_role;
grant select on table public.shared_programs to authenticated;

-- Snapshots: the owner writes them with a plain upsert, but only for a program they actually share.
alter table public.progress_snapshots enable row level security;
create policy "progress_snapshots: owner can read" on public.progress_snapshots
  for select to authenticated using ((select auth.uid()) = user_id);
create policy "progress_snapshots: owner can insert shared" on public.progress_snapshots
  for insert to authenticated
  with check ((select auth.uid()) = user_id and exists (
    select 1 from public.shared_programs sp
    where sp.enrollment_id = progress_snapshots.enrollment_id and sp.user_id = (select auth.uid())));
create policy "progress_snapshots: owner can update shared" on public.progress_snapshots
  for update to authenticated
  using ((select auth.uid()) = user_id)
  with check ((select auth.uid()) = user_id and exists (
    select 1 from public.shared_programs sp
    where sp.enrollment_id = progress_snapshots.enrollment_id and sp.user_id = (select auth.uid())));
revoke all on table public.progress_snapshots from public, anon, authenticated, service_role;
grant select, insert, update on table public.progress_snapshots to authenticated;

-- circles, cheers, reports: RLS on, no policies, no grants. Reached through RPCs only.
```

The `shared_programs` subquery runs under the caller's own-row policy, so there is no recursion.

### RPCs

| RPC | Returns | Does |
|---|---|---|
| `join_community(p_rules_version int)` | void | upserts `community_members`; refuses an outdated rules version |
| `leave_community()` | void | removes your memberships, shares, snapshots, invites and cheers; keeps the blocks **you** made (they protect you; listed in Settings) |
| `create_invite()` | `(code, expires_at)` | a new pair circle with you in it and a code; at most 3 live invites, at most 5 buddies, 20 invites a day |
| `accept_invite(p_code text)` | circle id, or **null** | see below |
| `set_shared(p_enrollment uuid, p_circle uuid, p_on boolean)` | void | adds or removes the share; removing the last share of an enrollment deletes its snapshot |
| `get_circle_feed()` | rows: circle, member id, joined, snapshot json | every other member of your circles, minus blocked pairs, with their snapshots for programs shared into that circle |
| `send_cheer(p_to uuid, p_kind smallint, p_enrollment uuid)` | boolean | `false` when throttled, not a buddy, blocked or banned (one answer, so a block isn't revealed) |
| `get_cheers(p_since timestamptz)`, `mark_cheers_seen(p_until timestamptz)` | rows / void | your received cheers, from people you still share a circle with and haven't blocked |
| `leave_circle(p_circle uuid)` | void | removes you; a pair with one member left is deleted (cascades shares and cheers) |
| `block_user(p_user uuid)`, `unblock_user(p_user uuid)` | void | block also leaves every pair you share with them and deletes unseen cheers between you |
| `report_user(p_user uuid, p_circle uuid, p_reason smallint, p_block boolean)` | void | files the report; `p_block` (default on in the UI) blocks too |

`accept_invite` in full, because it is the one that strangers can poke at:

```sql
create function public.accept_invite(p_code text)
returns uuid
language plpgsql
security definer
set search_path = ''
as $$
declare
  me uuid := (select auth.uid());
  v_code text := upper(translate(p_code, 'OoIiLl- ', '001111'));  -- Crockford: O→0, I/L→1, drop - and spaces
  inv public.circle_invites;
begin
  if me is null or not private.require_member(me) then
    raise exception 'not a community member' using errcode = '42501';
  end if;
  -- Ten wrong codes an hour. Failures return null instead of raising, so this row isn't rolled back.
  if private.count_events(me, 'accept-failed', interval '1 hour') >= 10 then
    return null;
  end if;

  select * into inv from public.circle_invites i where i.code = v_code for update;
  if inv.code is null or inv.used_by is not null or inv.expires_at < now() or inv.created_by = me
     or private.blocked_between(me, inv.created_by)
     or exists (select 1 from public.circle_members a join public.circle_members b using (circle_id)
                where a.user_id = me and b.user_id = inv.created_by)
     or (select count(*) from public.circle_members where user_id = me) >= 5
     or (select count(*) from public.circle_members where circle_id = inv.circle_id)
        >= (select max_members from public.circles where id = inv.circle_id) then
    insert into private.rate_events (user_id, action) values (me, 'accept-failed');
    return null;  -- one answer for every failure: a code can't be probed for who made it
  end if;

  update public.circle_invites set used_by = me, used_at = now() where code = inv.code;
  insert into public.circle_members (circle_id, user_id) values (inv.circle_id, me);
  return inv.circle_id;
end;
$$;

revoke all on function public.accept_invite(text) from public, anon, authenticated, service_role;
grant execute on function public.accept_invite(text) to authenticated;
```

Brute force: 32⁸ ≈ 1.1 × 10¹² codes, a handful live at any time, 10 tries an hour per account (and Supabase Auth's
own sign-up rate limits per IP). Codes are stored plain: they are short-lived, single use, and the creator needs to
see theirs again.

### Rate limits (server-enforced in `send_cheer`)

| What | Limit | Why |
|---|---|---|
| nudge (kind 2) | 1 per sender → recipient per 20 hours; only while the recipient's snapshot shows an `o` (open training day) today | a nudge on a rest day or a crossed day is noise |
| cheer, high five, me too | 5 per sender → recipient per 24 hours | enough to be warm, too few to spam |
| everything | 30 per sender per 24 hours | caps a compromised or hostile account |
| any cheer to a banned or blocked user | silently dropped (`false`) | |

### Housekeeping (`pg_cron`, daily)

Delete expired invites older than 7 days, and pair circles left with one member and no live invite (after an expiry, a leave or an account deletion); cheers older than 30 days;
`rate_events` older than 2 days; shares and snapshots of programs that ended more than 14 days ago (a buddy gets two
weeks to high-five a finished program). Reports are kept until handled plus 12 months.

## How it fits the row sync — and why it doesn't join it

The existing sync (`docs/sync.md`) is built for **your own rows, everywhere you are**: per-user RLS, push-then-pull
by `server_updated_at` cursor, last writer wins, tombstones, claiming signed-out rows. Community data is the
opposite on every axis:

| Row sync | Community |
|---|---|
| the rows are yours; foreign rows are deliberately ignored ("a local row … that belongs to another account is left alone") | the point is to read other people's data |
| the device is the source of truth; the server mirrors | the server is the source of truth: memberships, blocks, rate limits |
| deletes are tombstones that propagate | unshare, block and leave must make data vanish **now**, not after a tombstone syncs |
| works offline, merges later | an invite, a cheer or a block offline makes no sense to queue |

So community is **not** a `SyncTable` and adds nothing to `SyncEngine.Tables` or `sync-classification.md`'s synced
rows. It reuses three things:

- **The scheduler.** Publishing snapshots runs as the **last step of a sync pass** in `SyncService` (after the tables,
  same account guard, same backoff and `Offline` state). Sync is Free and on for every signed-in user (Task G), and
  community requires sign-in, so the pass is always there. A snapshot is rebuilt from local truth every time, so
  there is no queue: the newest state wins.
- **The client.** `ISupabaseRest` gains a typed `RpcAsync` (Task C's `delete_my_account` call is the first RPC; reuse
  its shape) and the snapshot upsert reuses `UpsertAsync`.
- **User scope.** The local cache below is keyed by account and cleared on every switch, like everything else.

**Considered and rejected: a read-through RPC over the synced rows** (the buddy's device reads your
`completions`/`enrollments`/`schedule_shifts` for shared enrollments and computes the strip itself). It avoids a second
write path, but exposes more than needed (every crossing timestamp, late crosses, shifts), ties the sync schema to
the buddy protocol forever, needs the custom program JSON (free text) to compute anything for an own schedule, and two
app versions could compute different streaks for the same person. The snapshot is the data-minimizing contract:
what's in the row is what's shared, which is also what the privacy policy and the pgTAP tests can state exactly.

### Client side (for the implementation plan, not now)

- Core `Community/`: `SnapshotBuilder` (pure: enrollment + schedule + completions → snapshot; TDD), `CommunityService`
  (feed fetch, cache, publish step, cheers), `CommunityInviteCode` (normalize and format, like `AccountViewModel.NormalizeCode`).
- Local-only storage step: `CommunityCacheEntity(UserId, FeedJson, CheersJson, FetchedAt)`; not synced, listed in
  `sync-classification.md` as per device, per account.
- Nicknames: synced setting `buddy-name:{memberId}` (follows your account to your other devices; the buddy never sees it).
- Feed refresh: app start, resume (at most once a minute), opening Buddy detail, after a share change. No Realtime
  subscription in v1.

## Privacy

- **Opt-in twice.** Joining shares nothing. Each program is shared with each buddy by an explicit tick, with a preview
  of exactly what they'll see. Apple treats fitness data as especially sensitive and allows disclosure only with
  permission [A1 5.1.3]; Google's Data safety form doesn't count a transfer as "sharing" when it follows "a specific
  user-initiated action where the user reasonably expects the data to be shared" [G3], which a tick next to a named
  buddy is.
- **Minimal.** The snapshot table above is the whole disclosure. No email, no name, no ink, no free text.
- **Stopping.** *Stop sharing* deletes the share and, with the last share, the snapshot, in the same RPC. *Leave*
  dissolves the pair. *Leave community* removes all your community rows except the blocks you made. The other side
  sees "This buddy link ended" once, with no reason.
- **Blocking** is silent for the blocked person (their cheers return `false` like a throttle), survives leaving, and
  prevents any future pairing in either direction. Settings → Community → Blocked lists them by the nickname you gave
  them (or "Blocked on 3 Dec") with **Unblock**.
- **Account deletion** removes everything: memberships, invites, shares, snapshots, cheers sent and received, blocks
  in both directions, reports about you. A report you filed about someone stays, with your id removed, so a
  moderation decision isn't lost. Pairs you were in are dissolved by the cascade (the circle is left with one member
  and is cleaned up). The pgTAP test for `delete_my_account` grows a community seed.
- **Signing out** keeps community on the server; the local cache is cleared, like any other account-scoped data.
- **Docs to change when it ships:** `docs/privacy.md` (a row: "You share a program with a buddy | its progress
  summary | that buddy, through Supabase"; push tokens in phase 2), `docs/terms.md` (community rules section),
  `docs/supabase.md`, `docs/accounts.md`.

## Moderation and abuse

What the stores require of apps with user-generated content, and how v1 meets it:

| Requirement | Source | v1 |
|---|---|---|
| filter objectionable material before it's posted | Apple 1.2 [A1] | nothing free-form can be posted: reactions are a fixed enum rendered from the recipient's own resources; nicknames never leave the account that typed them |
| report offensive content, with timely responses | Apple 1.2 [A1]; Google: "an in-app system for reporting and blocking objectionable UGC and users" [G1]; Microsoft 11.12 [M1] | **Report** on Buddy detail, separately labelled from Block as Google recommends [G2]; Martin gets an email per report (database webhook → Edge Function → the SMTP set up for sign-in) |
| block abusive users | Apple 1.2; Google: 1:1 interaction "must provide an in-app functionality for blocking users" [G1] | **Block** on Buddy detail and in the report flow |
| published contact information | Apple 1.2 [A1] | the contact address in About, privacy and terms (the same TBD as #95's) |
| accept terms before contributing, not skippable | Google [G1][G2] | **Join** records `rules_version`; a new version asks again before the next share or cheer |
| terms / content guidelines reachable in-product and on the web | Microsoft 11.12 [M1] | `docs/community-rules.md` on GitHub, linked from Join and Settings → Community |
| ongoing moderation, timely action | Google [G2] | Martin reviews reports (see open question 5); actions: no action, warn (email), ban from community (`banned_at`: every community RPC refuses; existing pairs dissolve) |

**Is v1 even UGC?** Google defines UGC as "content that users contribute to an app, and which is visible to or
accessible by at least a subset of the app's users" [G1]. Progress summaries and preset cheers arguably are, so v1
treats itself as UGC and ships every control above. It is cheap when there is no content to judge.

**What abuse looks like with no free text:** nudge spam (rate limits), unwanted contact from someone you paired
with (leave, block), a pressuring partner seeing you skip (stop sharing is instant and silent), and a hostile account
farming invite codes (throttles, codes are useless without someone choosing to share one). The **community rules** say
so in plain words: be kind, rest days are rest days, don't pressure anyone to train when hurt, we may remove you.

**Free text later** would mean: a word filter in both languages before insert, report by message, Martin able to read
reported messages (privacy policy change), and Apple's "Messaging and Chat" answer becoming a firm yes. Not before
the rest has proven itself.

## Notifications

Reminders already exist and stay local (`docs/reminders.md`). Community adds:

**v1, in-app only.** Received cheers show as an InfoBar on Calendar on the next start or resume, newest first, grouped
("Petr and Jana cheered you on"). No push infrastructure, works on every head including WebAssembly and Desktop.
Optionally, a shared program's reminder text gains "Petr will see it." (a static line chosen at plan time from the
local share list and nickname, so it costs nothing and needs no network).

**Phase 2, push.**

- `push_devices(user_id, device_id, platform, token, updated_at)`, on delete cascade; FCM (Android), APNs (iOS), WNS
  (packaged Windows). Not on WebAssembly (no service worker today) or Desktop Skia: those keep the in-app InfoBar.
- A database webhook on `cheers` insert → an Edge Function that sends, **holding** a message that lands in the
  recipient's quiet hours (default 21:00–08:00 in their `time_zone`) until the window ends, and **dropping** a held
  nudge if the recipient's snapshot shows today crossed by then. Cheers coalesce: at most one push per sender per
  hour.
- **Mute nudges from this buddy** (server-side flag on the membership) keeps cheers but stops nudge pushes.
- Push tokens are new personal data: privacy policy row, Apple App Privacy "Device ID" (app functionality), Google
  Data safety.

## Free vs Pro

**All of it is Free**, in every phase: buddies, sharing, cheers, nudges, push, groups. It's accountability (product
spec: "accountability isn't paywalled"), and a buddy who can't join because the other one didn't pay is the worst
possible funnel.

The limits (5 buddies, 3 live invites, rate limits) are **abuse controls, the same for everyone**, never a Pro upsell.
No new `ProFeature` value and no `FeatureGate` change. If Pro ever touches community it is cosmetic and
viewer-side only (your marker color drawing your buddy's strip), which already falls out of the existing marker
color gate.

## Offline

| Action | Offline |
|---|---|
| see buddies | the cached feed, labelled "as of 14:02"; the strip renders from cache |
| a buddy's stale data | "No update since Tuesday" when `as_of_day_number` is behind the viewer's today: the honest signal, not an error |
| publishing your progress | waits for the next sync pass; rebuilt from local truth, never queued |
| cheer, nudge, invite, accept, share, leave, block, report | disabled with "You're offline" (a cheer delivered six hours late is worse than none) |
| time zones | each snapshot is computed in the owner's local date; "today" in a buddy's card is *their* today, and the card says "their time" when the dates differ |

## Accessibility

Follows `docs/accessibility.md`:

- The buddy card reads as one sentence: "Petr, Insanity, day 23 of 63, crossed today, 5-day streak, updated 10
  minutes ago." Each strip cell has its own name ("Monday 8 December, crossed"); keyboard moves through the strip like
  the calendar grid.
- States differ by shape, not color alone: X, half X (`/`), rest dot, empty box for missed, outlined box for open
  today. High contrast uses system brushes.
- Cheer and nudge buttons have names and tooltips; "Cheer sent" is announced through a live region; a refused cheer
  says why in words ("You've already nudged Petr today").
- Reduced motion: received cheers appear without animation.
- The invite code is shown as `7KQM-2XWP` in a large monospace style, read character by character
  (`AutomationProperties.Name` spaces them out); entry accepts lowercase, spaces, dashes and the Crockford
  look-alikes (O→0, I/L→1). Copy and Share both available, so nobody has to dictate it.

## Localization (en + cs)

- Every string in both `Strings/en` and `Strings/cs` `Resources.resw`, including the community rules page (a Czech
  version under `docs/`).
- Cheers are an enum, so each person reads them in **their own** language whatever the sender's: a free benefit of
  no free text.
- Counts through `PluralForms` (`_One`, `_Few`, `_Other`): "5 dní v řadě", "2 dny", "1 den".
- The shared invite text is in the sender's language (the recipient may not have the app yet).
- Dates and "updated 10 minutes ago" in the viewer's culture.

## Store review implications

- **Apple 1.2 (UGC)** [A1]: covered by the moderation table. App Review notes should explain that reactions are a
  fixed set and point at Report and Block.
- **Apple 5.1.1(v) account deletion** [A1]: Task C's in-app deletion covers community through the cascade.
- **Apple 5.1.2 / 5.1.3** [A1]: fitness data shared only with permission, per program; never used for anything else.
- **Apple 1.4.5** [A1]: no challenges, wagers or pressure to train through rest days; nudges are blocked on rest days.
- **Apple age rating** [A2][A3]: "Messaging and Chat" ("users can directly communicate with one another") → answer
  **yes** for the fixed reactions, to be safe; it does not raise the rating by itself (it sits in 4+). "User-Generated
  Content" (broadly distributed) → no. "Social Media" (feed or discovery) → **no**, which keeps the app out of the 13+
  social media category. The new questions are required for submissions since September 2026 [A3].
- **Apple App Privacy label**: Fitness (linked to the user, app functionality); phase 2 adds Device ID.
- **Apple 2.1 / review access**: sign-in is an emailed code, so App Review needs a way in. A reviewer account with a
  pre-paired demo buddy (seeded snapshot) shows the feature; how the reviewer gets the code is open question 8 (it
  already affects sync).
- **Google Play UGC** [G1][G2]: terms accepted before contributing, report and block both present and separately
  labelled, moderation process documented. **Data safety** [G3]: Fitness info collected; transfer to a buddy is
  user-initiated, so not "shared". **IARC questionnaire**: "users can interact" → yes.
- **Microsoft Store 11.12** [M1]: rules reachable in the app and on the web; in-app report.
- **Store listing** (`store/README.md`): community stays out of the listing until the hosted project is live and it
  ships, the same rule as sync.

## Open questions for Martin

1. **Direction:** buddies first on a circle model, groups as phase 3, public progress never. Agree?
2. **No free text at all in v1:** local-only nicknames, fixed reactions, no profile name or avatar. OK, or do you want
   a display name (UGC, then it needs a filter)?
3. **What a buddy sees:** the snapshot above with a 28-day strip and the streak. Too much or too little? Show the
   tracking mode (strict/lenient)?
4. **Minimum age** for community: 13 (the app's floor), 15 (Czech digital consent age), or 16 (strictest in the EU)?
   A self-declared "I'm at least N" on Join, or Apple's Declared Age Range API on iOS?
5. **Moderation commitment:** you are the moderator. Is an email per report and a 48-hour response target realistic?
   Which contact address (still TBD in privacy and terms)?
6. **Push in phase 2:** worth FCM + APNs + WNS credentials, an Edge Function and a privacy change, or keep in-app
   forever and lean on the existing reminders?
7. **Limits:** 5 buddies, 48-hour single-use codes, 3 live invites. Right numbers?
8. **App Review sign-in:** how does a reviewer receive the email code? (A dedicated reviewer inbox you watch during
   review, a password sign-in only for that account, or something else.) This blocks sync's review too.
9. **Ending:** is the other side told "This buddy link ended" (current draft), or does the buddy just disappear?
   Should finished programs stay visible to buddies for 14 days?
10. **Share a picture of my calendar** (OS share sheet, no server): file as a separate small issue?

## Sources

- [A1] Apple, App Store Review Guidelines: 1.2 User-Generated Content, 1.4.5, 5.1.1(v), 5.1.2, 5.1.3, 5.1.4 —
  https://developer.apple.com/app-store/review/guidelines/
- [A2] Apple, App Store Connect Help, Age ratings values and definitions (Messaging and Chat, User-Generated Content,
  Social Media, Parental Controls, Age Assurance) — https://developer.apple.com/help/app-store-connect/reference/age-ratings
- [A3] Apple Developer News, 2026-07-09, "Age rating questionnaire now includes social media questions" —
  https://developer.apple.com/news?id=tlur8uvi
- [G1] Google Play Policy Center, User Generated Content —
  https://support.google.com/googleplay/android-developer/answer/9876937
- [G2] Google Play Console Help, Understanding the User Generated Content policy (report and block, terms acceptance,
  moderation) — https://support.google.com/googleplay/android-developer/answer/12923286
- [G3] Google Play Console Help, Provide information for Google Play's Data safety section —
  https://support.google.com/googleplay/android-developer/answer/10787469
- [M1] Microsoft Store Policies 7.20 (effective 2026-10-22), 11.12 User Generated Content —
  https://learn.microsoft.com/en-us/windows/apps/publish/store-policies

All checked on 2026-12-11.
