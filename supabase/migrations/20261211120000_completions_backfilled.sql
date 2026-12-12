-- Crosses marked in bulk for days done before the app (storage v7). Rows from older clients were crossed live.
alter table public.completions
  add column backfilled boolean not null default false;
