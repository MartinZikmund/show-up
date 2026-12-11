-- In-app account deletion (App Store 5.1.1(v), Google Play): the signed-in user deletes their own auth.users row,
-- and every synced table goes with it through its `on delete cascade` foreign key. No storage cleanup: the only
-- bucket (catalog-heroes) holds published catalog art, never user files.
--
-- SECURITY DEFINER because `authenticated` has no privileges on auth.users. Safe because the function takes no
-- arguments, deletes only the caller (auth.uid() from the verified JWT; null for anyone else, deleting nothing),
-- and resolves every name schema-qualified with an empty search_path.
create function public.delete_my_account()
returns void
language plpgsql
security definer
set search_path = ''
as $$
begin
  delete from auth.users where id = (select auth.uid());
end;
$$;

comment on function public.delete_my_account() is
  'Deletes the calling user and, by cascade, every row they synced. docs/accounts.md.';

-- Postgres grants EXECUTE to PUBLIC by default, and Supabase's default privileges add anon and service_role.
revoke all on function public.delete_my_account() from public, anon, authenticated, service_role;
grant execute on function public.delete_my_account() to authenticated;
