-- public.delete_my_account(): who may call it, what it deletes (the caller and their synced rows) and what it leaves.
begin;
create extension if not exists pgtap with schema extensions;

select plan(18);

insert into auth.users (id, aud, role, email)
values
  ('11111111-1111-1111-1111-111111111111', 'authenticated', 'authenticated', 'a@example.com'),
  ('22222222-2222-2222-2222-222222222222', 'authenticated', 'authenticated', 'b@example.com');

create schema tests;

-- One row per synced table for the user, with each table's own non-null columns.
create function tests.seed(owner uuid)
returns void
language plpgsql
as $fn$
begin
  insert into public.enrollments (id, user_id, device_id, created_at, updated_at, program_id, program_revision, track_id, start_day_number)
  values (gen_random_uuid(), owner, 'dev', now(), now(), 'insanity', 1, 'main', 739580);
  insert into public.completions (id, user_id, device_id, created_at, updated_at, enrollment_id, day_index, session_index, completed_on_day_number, completed_at)
  values (gen_random_uuid(), owner, 'dev', now(), now(), gen_random_uuid(), 0, 0, 739580, now());
  insert into public.schedule_shifts (id, user_id, device_id, created_at, updated_at, enrollment_id, from_day_number, days)
  values (gen_random_uuid(), owner, 'dev', now(), now(), gen_random_uuid(), 739580, 2);
  insert into public.bonus_workouts (id, user_id, device_id, created_at, updated_at, title, day_number)
  values (gen_random_uuid(), owner, 'dev', now(), now(), 'Walk', 739580);
  insert into public.notes (id, user_id, device_id, created_at, updated_at, enrollment_id, subject_key, text)
  values (gen_random_uuid(), owner, 'dev', now(), now(), gen_random_uuid(), 'n:p:insanity', 'Felt strong');
  insert into public.metric_entries (id, user_id, device_id, created_at, updated_at, subject_key, workout_id, metric_id, value)
  values (gen_random_uuid(), owner, 'dev', now(), now(), 'm:s:x:0:0', 'fit-test', 'suicide-jumps', 18);
  insert into public.reminders (id, user_id, device_id, created_at, updated_at, minutes_of_day, days_mask, enabled)
  values (gen_random_uuid(), owner, 'dev', now(), now(), 420, 127, true);
  insert into public.custom_programs (id, user_id, device_id, created_at, updated_at, subject_key, revision, program_json)
  values (gen_random_uuid(), owner, 'dev', now(), now(), 'c:custom-1', 1, '{}');
  insert into public.synced_settings (id, user_id, device_id, created_at, updated_at, subject_key, key, value)
  values (gen_random_uuid(), owner, 'dev', now(), now(), 'k:MarkerColor', 'MarkerColor', '#D9372B');
end;
$fn$;

-- The user's rows across all nine synced tables.
create function tests.rows_of(owner uuid)
returns int
language sql
as $fn$
  select (
    (select count(*) from public.enrollments where user_id = owner)
    + (select count(*) from public.completions where user_id = owner)
    + (select count(*) from public.schedule_shifts where user_id = owner)
    + (select count(*) from public.bonus_workouts where user_id = owner)
    + (select count(*) from public.notes where user_id = owner)
    + (select count(*) from public.metric_entries where user_id = owner)
    + (select count(*) from public.reminders where user_id = owner)
    + (select count(*) from public.custom_programs where user_id = owner)
    + (select count(*) from public.synced_settings where user_id = owner)
  )::int;
$fn$;

select tests.seed('11111111-1111-1111-1111-111111111111');
select tests.seed('22222222-2222-2222-2222-222222222222');

-- Shape.
select has_function('public', 'delete_my_account', array[]::name[], 'delete_my_account() exists');
select function_returns('public', 'delete_my_account', array[]::name[], 'void', 'it returns nothing');
select is_definer('public', 'delete_my_account', array[]::name[], 'it is SECURITY DEFINER');
select is(
  (select proconfig from pg_proc where oid = 'public.delete_my_account()'::regprocedure),
  array['search_path=""'],
  'it runs with an empty search_path');

-- Who may call it.
select ok(not has_function_privilege('anon', 'public.delete_my_account()', 'execute'), 'anon cannot execute it');
select ok(not has_function_privilege('service_role', 'public.delete_my_account()', 'execute'), 'service_role cannot execute it');
select ok(has_function_privilege('authenticated', 'public.delete_my_account()', 'execute'), 'authenticated can execute it');
select is_empty($$
  select 1 from pg_proc p, aclexplode(p.proacl) a
  where p.oid = 'public.delete_my_account()'::regprocedure and a.grantee = 0
$$, 'PUBLIC has no grant on it');

set local role anon;
select set_config('request.jwt.claims', json_build_object('role', 'anon')::text, true);
select throws_ok('select public.delete_my_account()', '42501'::char(5), null::text, 'anon calling it is denied');
reset role;

-- An authenticated request without a user (no sub claim) deletes nobody.
set local role authenticated;
select set_config('request.jwt.claims', json_build_object('role', 'authenticated')::text, true);
select lives_ok('select public.delete_my_account()', 'without a user it runs');
reset role;
select is((select count(*)::int from auth.users where id in ('11111111-1111-1111-1111-111111111111', '22222222-2222-2222-2222-222222222222')), 2,
  'without a user nobody is deleted');

-- User A deletes their account.
select is(tests.rows_of('11111111-1111-1111-1111-111111111111'), 9, 'A has a row in every synced table');

set local role authenticated;
select set_config('request.jwt.claims', json_build_object('sub', '11111111-1111-1111-1111-111111111111', 'role', 'authenticated')::text, true);
select lives_ok('select public.delete_my_account()', 'A can delete their own account');
select lives_ok('select public.delete_my_account()', 'calling it again is harmless');
reset role;

select is((select count(*)::int from auth.users where id = '11111111-1111-1111-1111-111111111111'), 0, 'A is gone from auth.users');
select is(tests.rows_of('11111111-1111-1111-1111-111111111111'), 0, 'every synced row of A is gone');
select is((select count(*)::int from auth.users where id = '22222222-2222-2222-2222-222222222222'), 1, 'B is still there');
select is(tests.rows_of('22222222-2222-2222-2222-222222222222'), 9, 'every row of B is untouched');

select * from finish();
rollback;
