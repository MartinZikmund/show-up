-- enrollments.strikes_since_day_number and end_reason: strikes off by default, Failed (2) accepted, unknown reasons refused.
begin;
create extension if not exists pgtap with schema extensions;

select plan(7);

select has_column('public', 'enrollments', 'strikes_since_day_number', 'enrollments has strikes_since_day_number');
select col_type_is('public', 'enrollments', 'strikes_since_day_number', 'integer', 'strikes_since_day_number is an int');
select col_is_null('public', 'enrollments', 'strikes_since_day_number', 'strikes_since_day_number is nullable (off)');

insert into auth.users (id, aud, role, email)
values ('00000000-0000-0000-0000-0000000000e9', 'authenticated', 'authenticated', 'strikes@example.com');

create function pg_temp.ins(reason int, since int) returns void language sql as $$
  insert into public.enrollments (id, user_id, device_id, created_at, updated_at, program_id, program_revision, track_id, start_day_number, ended_at, end_reason, strikes_since_day_number)
  values (gen_random_uuid(), '00000000-0000-0000-0000-0000000000e9', 'd', now(), now(), 'p', 1, 't', 739000, case when reason is null then null else now() end, reason, since);
$$;

select lives_ok($$select pg_temp.ins(null, null)$$, 'an active program with strikes off is fine');
select lives_ok($$select pg_temp.ins(2, 739010)$$, 'a struck-out program is fine');
select lives_ok($$select pg_temp.ins(1, null)$$, 'an abandoned program is still fine');
select throws_ok($$select pg_temp.ins(3, null)$$, '23514'::char(5), null::text, 'an unknown end reason is refused');

select * from finish();
rollback;
