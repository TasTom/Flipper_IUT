begin;

create table if not exists flipper_private.blocked_initials (
    initials text primary key check (initials collate "C" ~ '^[A-Z]{3}$')
);
alter table flipper_private.blocked_initials enable row level security;
revoke all on table flipper_private.blocked_initials from public, anon, authenticated;

insert into flipper_private.blocked_initials (initials) values
    ('ASS'), ('BIT'), ('COK'), ('CON'), ('CUL'), ('CUM'), ('DIC'), ('ENC'), ('FAG'),
    ('FDP'), ('FTG'), ('FUC'), ('FUK'), ('HOE'), ('JIZ'), ('KKK'), ('KYS'), ('MER'),
    ('NIG'), ('NTM'), ('NUL'), ('NUT'), ('PDS'), ('PED'), ('PUT'), ('SAL'), ('SEX'),
    ('SUC'), ('TDC'), ('TIT'), ('XXX')
on conflict (initials) do nothing;

-- Masque les pseudos déjà publiés sans retirer leurs points du classement.
update flipper_private.scores s
set initials = 'XXX'
where s.initials <> 'XXX'
  and exists (
      select 1 from flipper_private.blocked_initials b where b.initials = s.initials
  );

-- Le masquage reste appliqué côté serveur pour les anciens clients WebGL déjà déployés.
create or replace function public.flipper_top_scores()
returns table (initials text, score integer)
language sql stable security definer set search_path = ''
as $$
    select case
               when exists (
                   select 1 from flipper_private.blocked_initials b where b.initials = s.initials
               ) then 'XXX'
               else s.initials
           end as initials,
           s.score as score
    from flipper_private.scores s
    order by s.score desc, s.id
    limit 100;
$$;

revoke all on function public.flipper_top_scores() from public, anon, authenticated;
grant execute on function public.flipper_top_scores() to anon;

create or replace function public.flipper_submit_score(p_run_id uuid, p_initials text, p_score integer)
returns boolean
language plpgsql security definer set search_path = ''
as $$
declare
    started timestamptz;
    elapsed_seconds double precision;
begin
    if p_run_id is null or p_initials is null or p_initials collate "C" !~ '^[A-Z]{3}$'
        or p_score is null or p_score <= 0 then
        raise exception 'Invalid flipper score' using errcode = '22023';
    end if;

    if exists (select 1 from flipper_private.blocked_initials b where b.initials = p_initials) then
        raise exception 'Reserved flipper initials' using errcode = '22023';
    end if;

    select started_at into started from flipper_private.run_tickets
    where id = p_run_id for update;
    if not found then
        raise exception 'Missing or expired flipper ticket' using errcode = '22023';
    end if;

    if exists (select 1 from flipper_private.scores s where s.run_id = p_run_id) then
        return exists (
            select 1 from flipper_private.scores s
            where s.run_id = p_run_id and s.initials = p_initials and s.score = p_score
        );
    end if;

    elapsed_seconds := extract(epoch from pg_catalog.clock_timestamp() - started);
    if elapsed_seconds < 5 or elapsed_seconds > 21600 or p_score > 2000000 + elapsed_seconds * 200000 then
        raise exception 'Flipper score outside the permitted range' using errcode = '22023';
    end if;

    perform pg_catalog.pg_advisory_xact_lock(807383, 100);
    if exists (
        select 1 from flipper_private.scores s
        where s.score >= p_score offset 99 limit 1
    ) then
        return false;
    end if;

    insert into flipper_private.scores (run_id, initials, score)
    values (p_run_id, p_initials, p_score);
    return true;
end;
$$;

revoke all on function public.flipper_submit_score(uuid, text, integer) from public, anon, authenticated;
grant execute on function public.flipper_submit_score(uuid, text, integer) to anon;
commit;
