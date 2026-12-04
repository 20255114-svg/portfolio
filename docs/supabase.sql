-- =====================================================================
--  Portfolio database  -  paste ALL of this into Supabase > SQL Editor > Run
-- =====================================================================

create table if not exists public.course (
    course_id    integer generated always as identity primary key,
    course_code  varchar(20)  not null,
    course_name  varchar(150) not null,
    constraint uq_course_code unique (course_code),
    constraint ck_course_code_format check (course_code ~ '^[A-Za-z]+[0-9]+$')
);

create table if not exists public.project (
    project_id   integer generated always as identity primary key,
    course_id    integer      not null,
    title        varchar(200) not null,
    description  text,
    youtube_url  varchar(300),
    featured     boolean      not null default false,
    created_at   timestamptz  not null default now(),
    updated_at   timestamptz  not null default now(),
    constraint fk_project_course
        foreign key (course_id) references public.course (course_id) on delete cascade
);

create table if not exists public.project_image (
    project_image_id integer generated always as identity primary key,
    project_id       integer      not null,
    image_path       varchar(500) not null,
    constraint fk_project_image_project
        foreign key (project_id) references public.project (project_id) on delete cascade,
    constraint uq_project_image unique (project_id, image_path)
);

create index if not exists ix_project_course   on public.project (course_id);
create index if not exists ix_project_featured on public.project (featured, updated_at desc);
create index if not exists ix_project_image_project on public.project_image (project_id);

-- The website talks to Postgres directly (it bypasses RLS). Turning RLS on with no
-- policies stops anyone from reading/writing these tables through the public API key.
alter table public.course        enable row level security;
alter table public.project       enable row level security;
alter table public.project_image enable row level security;

-- Storage bucket for uploaded images / videos / PDFs / DOCX (public read, 50 MB per file)
insert into storage.buckets (id, name, public, file_size_limit)
values ('portfolio', 'portfolio', true, 52428800)
on conflict (id) do update set public = true, file_size_limit = 52428800;

-- OPTIONAL first course so the home page is not empty:
-- insert into public.course (course_code, course_name) values ('DBWEB1', 'Database and Web Development 1');