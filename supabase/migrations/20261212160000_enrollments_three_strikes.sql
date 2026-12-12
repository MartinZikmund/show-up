-- Three strikes (storage v9, docs/three-strikes.md).
-- enrollments: the day it counts from (null until first on), strikes_off (switched off, the day kept), a pause while the program is read-only with the strike day indexes
-- carried over it ("3;5"), and the week start the program began with (0 Sunday ... 6 Saturday; null on older programs).
-- completions: the crossing device's UTC offset, so lateness is judged on its wall clock.
-- end_reason gains 2 (Failed, struck out); it had no check before, so this also pins the known reasons.
alter table public.enrollments
  add column strikes_since_day_number int,
  add column strikes_off boolean not null default false,
  add column strikes_paused_on_day_number int,
  add column strikes_carried text,
  add column week_start int,
  add constraint enrollments_end_reason_valid check (end_reason in (0, 1, 2)),
  add constraint enrollments_strikes_carried_size check (octet_length(strikes_carried) <= 1024),
  add constraint enrollments_week_start_valid check (week_start between 0 and 6);

alter table public.completions
  add column completed_offset_minutes int,
  add constraint completions_completed_offset_valid check (completed_offset_minutes between -1080 and 1080);
