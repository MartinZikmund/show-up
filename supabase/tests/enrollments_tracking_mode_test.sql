-- enrollments.mode and mode_history: lenient by default, only the two known modes, history capped.
begin;
create extension if not exists pgtap with schema extensions;

select plan(9);

select has_column('public', 'enrollments', 'mode', 'enrollments has mode');
select col_type_is('public', 'enrollments', 'mode', 'integer', 'mode is an int');
select col_not_null('public', 'enrollments', 'mode', 'mode is not null');
select col_default_is('public', 'enrollments', 'mode', '0', 'mode defaults to lenient');
select has_column('public', 'enrollments', 'mode_history', 'enrollments has mode_history');
select col_type_is('public', 'enrollments', 'mode_history', 'text', 'mode_history is text');

insert into auth.users (id, aud, role, email)
values ('00000000-0000-0000-0000-0000000000e8', 'authenticated', 'authenticated', 'mode@example.com');

create function pg_temp.ins(m int, history text) returns void language sql as $$
  insert into public.enrollments (id, user_id, device_id, created_at, updated_at, program_id, program_revision, track_id, start_day_number, mode, mode_history)
  values (gen_random_uuid(), '00000000-0000-0000-0000-0000000000e8', 'd', now(), now(), 'p', 1, 't', 739000, m, history);
$$;

select lives_ok($$select pg_temp.ins(1, '739010:0')$$, 'strict with a history is fine');
select throws_ok($$select pg_temp.ins(2, null)$$, '23514'::char(5), null::text, 'an unknown mode is refused');
select throws_ok($$select pg_temp.ins(0, repeat('x', 4097))$$, '23514'::char(5), null::text, 'mode_history over 4 KB is refused');

select * from finish();
rollback;
