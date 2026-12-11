-- Strict or lenient tracking per enrollment (storage v8, docs/tracking-modes.md). Rows from older clients are lenient,
-- which is how every program ran before. mode_history holds the earlier periods ("untilDayNumber:mode;...").
alter table public.enrollments
  add column mode int not null default 0,
  add column mode_history text,
  add constraint enrollments_mode_valid check (mode in (0, 1)),
  add constraint enrollments_mode_history_size check (octet_length(mode_history) <= 4096);
