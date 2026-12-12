-- completions.backfilled: a non-null boolean that defaults to false, so rows from older clients count as live crosses.
begin;
create extension if not exists pgtap with schema extensions;

select plan(4);

select has_column('public', 'completions', 'backfilled', 'completions has backfilled');
select col_type_is('public', 'completions', 'backfilled', 'boolean', 'backfilled is a boolean');
select col_not_null('public', 'completions', 'backfilled', 'backfilled is not null');
select col_default_is('public', 'completions', 'backfilled', 'false', 'backfilled defaults to false');

select * from finish();
rollback;
