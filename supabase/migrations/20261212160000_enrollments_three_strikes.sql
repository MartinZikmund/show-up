-- Three strikes per enrollment (storage v9, docs/three-strikes.md): the day number it counts from, null while it's off.
-- end_reason gains 2 (Failed, struck out); it had no check before, so this also pins the known reasons.
alter table public.enrollments
  add column strikes_since_day_number int,
  add constraint enrollments_end_reason_valid check (end_reason in (0, 1, 2));
