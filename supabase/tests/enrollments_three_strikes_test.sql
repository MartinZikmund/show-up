-- Three strikes columns: strikes off by default, Failed (2) accepted, unknown reasons and week starts refused, sizes capped.
begin;
create extension if not exists pgtap with schema extensions;

select plan(18);

select has_column('public', 'enrollments', 'strikes_since_day_number', 'enrollments has strikes_since_day_number');
select col_type_is('public', 'enrollments', 'strikes_since_day_number', 'integer', 'strikes_since_day_number is an int');
select col_is_null('public', 'enrollments', 'strikes_since_day_number', 'strikes_since_day_number is nullable (off)');
select col_type_is('public', 'enrollments', 'strikes_paused_on_day_number', 'integer', 'strikes_paused_on_day_number is an int');
select col_type_is('public', 'enrollments', 'strikes_carried', 'text', 'strikes_carried is text');
select col_type_is('public', 'enrollments', 'strikes_at_end', 'text', 'strikes_at_end is text');
select col_type_is('public', 'enrollments', 'week_start', 'integer', 'week_start is an int');
select col_type_is('public', 'completions', 'completed_offset_minutes', 'integer', 'completed_offset_minutes is an int');

insert into auth.users (id, aud, role, email)
values ('00000000-0000-0000-0000-0000000000e9', 'authenticated', 'authenticated', 'strikes@example.com');

create function pg_temp.ins(reason int, since int, week int default null, carried text default null) returns void language sql as $$
  insert into public.enrollments (id, user_id, device_id, created_at, updated_at, program_id, program_revision, track_id, start_day_number, ended_at, end_reason, strikes_since_day_number, week_start, strikes_carried)
  values (gen_random_uuid(), '00000000-0000-0000-0000-0000000000e9', 'd', now(), now(), 'p', 1, 't', 739000, case when reason is null then null else now() end, reason, since, week, carried);
$$;

create function pg_temp.cross(offset_minutes int) returns void language sql as $$
  insert into public.completions (id, user_id, device_id, created_at, updated_at, enrollment_id, day_index, session_index, completed_on_day_number, completed_at, completed_offset_minutes)
  values (gen_random_uuid(), '00000000-0000-0000-0000-0000000000e9', 'd', now(), now(), gen_random_uuid(), 0, 0, 739000, now(), offset_minutes);
$$;

select lives_ok($$select pg_temp.ins(null, null)$$, 'an active program with strikes off is fine');
select lives_ok($$select pg_temp.ins(2, 739010, 1, '3;5')$$, 'a struck-out program with a week start and carried strikes is fine');
select lives_ok($$select pg_temp.ins(1, null)$$, 'an abandoned program is still fine');
select throws_ok($$select pg_temp.ins(3, null)$$, '23514'::char(5), null::text, 'an unknown end reason is refused');
select throws_ok($$select pg_temp.ins(null, null, 7)$$, '23514'::char(5), null::text, 'an unknown week start is refused');
select throws_ok($$select pg_temp.ins(null, 739010, null, repeat('1;', 513))$$, '23514'::char(5), null::text, 'carried strikes over 1 KB are refused');
select throws_ok($$update public.enrollments set strikes_at_end = repeat('1;', 513) where user_id = '00000000-0000-0000-0000-0000000000e9'$$, '23514'::char(5), null::text, 'strike days at the end over 1 KB are refused');
select lives_ok($$select pg_temp.cross(-300)$$, 'a cross with its offset is fine');
select lives_ok($$select pg_temp.cross(null)$$, 'a cross without an offset (older client) is fine');
select throws_ok($$select pg_temp.cross(2000)$$, '23514'::char(5), null::text, 'an impossible offset is refused');

select * from finish();
rollback;
