CREATE EXTENSION IF NOT EXISTS "uuid-ossp";

CREATE TABLE IF NOT EXISTS public."TblRole" (
  "RoleId" integer GENERATED ALWAYS AS IDENTITY NOT NULL,
  "RoleName" text,
  "DeleteFlag" boolean DEFAULT false,
  CONSTRAINT tblrole_pkey PRIMARY KEY ("RoleId")
);

CREATE TABLE IF NOT EXISTS public."TblPermission" (
  "PermissionId" integer GENERATED ALWAYS AS IDENTITY NOT NULL,
  "PermissionName" text,
  "DeleteFlag" boolean DEFAULT false,
  CONSTRAINT tblpermission_pkey PRIMARY KEY ("PermissionId")
);

CREATE TABLE IF NOT EXISTS public."TblRolePermission" (
  "RolePermissionId" integer GENERATED ALWAYS AS IDENTITY NOT NULL,
  "RoleId" integer,
  "PermissionId" integer,
  "DeleteFlag" boolean DEFAULT false,
  CONSTRAINT tblrolepermission_pkey PRIMARY KEY ("RolePermissionId"),
  CONSTRAINT tblrolepermission_role_id_fkey FOREIGN KEY ("RoleId") REFERENCES public."TblRole"("RoleId"),
  CONSTRAINT tblrolepermission_permission_id_fkey FOREIGN KEY ("PermissionId") REFERENCES public."TblPermission"("PermissionId")
);

CREATE TABLE IF NOT EXISTS public."TblUser" (
  "UserId" integer GENERATED ALWAYS AS IDENTITY NOT NULL,
  "RoleId" integer,
  "FullName" text,
  "Email" text,
  "MobileNum" text,
  "PasswordHash" text,
  "CreatedAt" timestamp with time zone DEFAULT now(),
  "UpdatedAt" timestamp with time zone DEFAULT now(),
  "DeleteFlag" boolean DEFAULT false,
  CONSTRAINT tbluser_pkey PRIMARY KEY ("UserId"),
  CONSTRAINT tbluser_role_id_fkey FOREIGN KEY ("RoleId") REFERENCES public."TblRole"("RoleId")
);

CREATE TABLE IF NOT EXISTS public."TblUserToken" (
  "UserTokenId" integer GENERATED ALWAYS AS IDENTITY NOT NULL,
  "UserId" integer,
  "RefreshToken" text NOT NULL,
  "IsRevoked" boolean DEFAULT false,
  "ExpiresAt" timestamp with time zone,
  "CreatedAt" timestamp with time zone DEFAULT now(),
  "UpdatedAt" timestamp with time zone DEFAULT now(),
  "DeleteFlag" boolean DEFAULT false,
  CONSTRAINT tblusertoken_pkey PRIMARY KEY ("UserTokenId"),
  CONSTRAINT tblusertoken_user_id_fkey FOREIGN KEY ("UserId") REFERENCES public."TblUser"("UserId")
);

CREATE TABLE IF NOT EXISTS public."TblHoliday" (
  "id" bigint GENERATED ALWAYS AS IDENTITY NOT NULL,
  "holiday_date" date NOT NULL,
  "name" text NOT NULL,
  "is_deleted" boolean NOT NULL DEFAULT false,
  "created_at" timestamp with time zone NOT NULL DEFAULT now(),
  CONSTRAINT holidays_pkey PRIMARY KEY ("id"),
  CONSTRAINT holidays_holiday_date_key UNIQUE ("holiday_date")
);

CREATE TABLE IF NOT EXISTS public."TblSemester" (
  "Id" bigint GENERATED ALWAYS AS IDENTITY NOT NULL,
  "Name" text NOT NULL,
  "StartDate" date NOT NULL,
  "EndDate" date NOT NULL,
  "LectureEndDate" date,
  "IsDeleted" boolean NOT NULL DEFAULT false,
  "CreatedAt" timestamp with time zone NOT NULL DEFAULT now(),
  "UpdatedAt" timestamp with time zone NOT NULL DEFAULT now(),
  "UserId" integer,
  CONSTRAINT tblsemester_pkey PRIMARY KEY ("Id"),
  CONSTRAINT "FK_TblSemester_User" FOREIGN KEY ("UserId") REFERENCES public."TblUser"("UserId") ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS public."TblModule" (
  "Id" bigint GENERATED ALWAYS AS IDENTITY NOT NULL,
  "Name" text NOT NULL,
  "ModuleCode" text NOT NULL,
  "TeacherName" text,
  "IsDeleted" boolean NOT NULL DEFAULT false,
  "CreatedAt" timestamp with time zone NOT NULL DEFAULT now(),
  "UpdatedAt" timestamp with time zone NOT NULL DEFAULT now(),
  "SemesterId" bigint,
  "UserId" integer,
  CONSTRAINT tblmodule_pkey PRIMARY KEY ("Id"),
  CONSTRAINT tblmodule_semester_id_fkey FOREIGN KEY ("SemesterId") REFERENCES public."TblSemester"("Id"),
  CONSTRAINT "FK_TblModule_User" FOREIGN KEY ("UserId") REFERENCES public."TblUser"("UserId") ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS public."TblRecurringSchedule" (
  "Id" bigint GENERATED ALWAYS AS IDENTITY NOT NULL,
  "ModuleId" bigint NOT NULL,
  "SemesterId" bigint NOT NULL,
  "DayOfWeek" smallint NOT NULL CHECK ("DayOfWeek" >= 0 AND "DayOfWeek" <= 6),
  "StartTime" time without time zone NOT NULL,
  "EndTime" time without time zone NOT NULL,
  "EffectiveStartDate" date,
  "EffectiveEndDate" date,
  "IsActive" boolean NOT NULL DEFAULT true,
  "IsDeleted" boolean NOT NULL DEFAULT false,
  "CreatedAt" timestamp with time zone NOT NULL DEFAULT now(),
  "UpdatedAt" timestamp with time zone NOT NULL DEFAULT now(),
  "UserId" integer,
  CONSTRAINT tblrecurringschedule_pkey PRIMARY KEY ("Id"),
  CONSTRAINT recurring_schedules_module_id_fkey FOREIGN KEY ("ModuleId") REFERENCES public."TblModule"("Id"),
  CONSTRAINT recurring_schedules_semester_id_fkey FOREIGN KEY ("SemesterId") REFERENCES public."TblSemester"("Id"),
  CONSTRAINT "FK_TblRecurringSchedule_User" FOREIGN KEY ("UserId") REFERENCES public."TblUser"("UserId") ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS public."TblSession" (
  "Id" bigint GENERATED ALWAYS AS IDENTITY NOT NULL,
  "RecurringScheduleId" bigint NOT NULL,
  "ModuleId" bigint NOT NULL,
  "SemesterId" bigint NOT NULL,
  "SessionDate" date NOT NULL,
  "StartDatetime" timestamp with time zone NOT NULL,
  "EndDatetime" timestamp with time zone NOT NULL,
  "Status" text NOT NULL DEFAULT 'Not Marked'::text CHECK ("Status" = ANY (ARRAY['Not Marked'::text, 'Present'::text, 'Absent'::text, 'Cancelled'::text, 'Holiday'::text])),
  "MagicLinkToken" uuid NOT NULL DEFAULT uuid_generate_v4(),
  "GoogleEventId" text,
  "IsDeleted" boolean NOT NULL DEFAULT false,
  "CreatedAt" timestamp with time zone NOT NULL DEFAULT now(),
  "UpdatedAt" timestamp with time zone NOT NULL DEFAULT now(),
  "UserId" integer,
  CONSTRAINT tblsession_pkey PRIMARY KEY ("Id"),
  CONSTRAINT "TblSession_MagicLinkToken_key" UNIQUE ("MagicLinkToken"),
  CONSTRAINT class_sessions_recurring_schedule_id_fkey FOREIGN KEY ("RecurringScheduleId") REFERENCES public."TblRecurringSchedule"("Id"),
  CONSTRAINT class_sessions_module_id_fkey FOREIGN KEY ("ModuleId") REFERENCES public."TblModule"("Id"),
  CONSTRAINT class_sessions_semester_id_fkey FOREIGN KEY ("SemesterId") REFERENCES public."TblSemester"("Id"),
  CONSTRAINT "FK_TblSession_User" FOREIGN KEY ("UserId") REFERENCES public."TblUser"("UserId") ON DELETE CASCADE
);

-- Migration for existing databases: Time-bound Recurring Schedules
ALTER TABLE public."TblRecurringSchedule"
ADD COLUMN IF NOT EXISTS "EffectiveStartDate" date,
ADD COLUMN IF NOT EXISTS "EffectiveEndDate" date;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'check_recurring_schedule_dates'
    ) THEN
        ALTER TABLE public."TblRecurringSchedule"
        ADD CONSTRAINT check_recurring_schedule_dates 
        CHECK ("EffectiveStartDate" IS NULL OR "EffectiveEndDate" IS NULL OR "EffectiveStartDate" <= "EffectiveEndDate");
    END IF;
END $$;

-- Migration for Email OTP Registration & Forgot Password
DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = 'public' AND table_name = 'TblUser' AND column_name = 'IsEmailVerified') THEN
    ALTER TABLE public."TblUser" ADD COLUMN "IsEmailVerified" boolean NOT NULL DEFAULT false;
    UPDATE public."TblUser" SET "IsEmailVerified" = true; -- only on first add (FR-016)
  END IF;
END $$;

CREATE TABLE IF NOT EXISTS public."TblOtpCode" (
  "OtpCodeId" integer GENERATED ALWAYS AS IDENTITY NOT NULL,
  "UserId" integer NOT NULL,
  "Purpose" text NOT NULL,
  "CodeHash" text NOT NULL,
  "ExpiresAt" timestamp with time zone NOT NULL,
  "FailedAttempts" integer NOT NULL DEFAULT 0,
  "ConsumedAt" timestamp with time zone,
  "CreatedAt" timestamp with time zone DEFAULT now(),
  "UpdatedAt" timestamp with time zone DEFAULT now(),
  "DeleteFlag" boolean DEFAULT false,
  CONSTRAINT tblotpcode_pkey PRIMARY KEY ("OtpCodeId"),
  CONSTRAINT tblotpcode_user_id_fkey FOREIGN KEY ("UserId") REFERENCES public."TblUser"("UserId"),
  CONSTRAINT tblotpcode_purpose_check CHECK ("Purpose" IN ('VerifyEmail','ResetPassword'))
);

CREATE INDEX IF NOT EXISTS ix_tblotpcode_user_purpose_created
  ON public."TblOtpCode" ("UserId", "Purpose", "CreatedAt" DESC);

-- Performance Indexes (005-fix-performance-bottlenecks)
DROP INDEX IF EXISTS public.idx_tblholiday_date;

CREATE INDEX IF NOT EXISTS ix_tbluser_email
  ON public."TblUser" ("Email");

CREATE INDEX IF NOT EXISTS ix_tblusertoken_refreshtoken
  ON public."TblUserToken" ("RefreshToken");

CREATE INDEX IF NOT EXISTS ix_tblsession_semester_deleted_date
  ON public."TblSession" ("SemesterId", "IsDeleted", "SessionDate");

-- Registration needs the User role, and role management needs the Admin role
INSERT INTO public."TblRole" ("RoleName")
SELECT name FROM (VALUES ('Admin'), ('User')) AS required(name)
WHERE NOT EXISTS (SELECT 1 FROM public."TblRole" r WHERE r."RoleName" = name AND r."DeleteFlag" IS NOT TRUE);

-- Migration: one active holiday per date, and one active session per schedule slot
ALTER TABLE public."TblHoliday" DROP CONSTRAINT IF EXISTS holidays_holiday_date_key;
CREATE UNIQUE INDEX IF NOT EXISTS ux_tblholiday_date_active
  ON public."TblHoliday" ("holiday_date") WHERE NOT "is_deleted";

-- ScheduledDate is the date the schedule created the session for. It stays the same when the user moves the session.
ALTER TABLE public."TblSession"
  ADD COLUMN IF NOT EXISTS "ScheduledDate" date,
  ADD COLUMN IF NOT EXISTS "DeletedByUser" boolean NOT NULL DEFAULT false;
UPDATE public."TblSession" SET "ScheduledDate" = "SessionDate" WHERE "ScheduledDate" IS NULL;
ALTER TABLE public."TblSession" ALTER COLUMN "ScheduledDate" SET NOT NULL;

-- Keep the marked copy, then the oldest. Hide the other copies.
UPDATE public."TblSession" s SET "IsDeleted" = true
FROM (
  SELECT "Id", row_number() OVER (
    PARTITION BY "RecurringScheduleId", "ScheduledDate"
    ORDER BY ("Status" IN ('Present', 'Absent')) DESC, ("Status" = 'Cancelled') DESC, "Id") AS copy_number
  FROM public."TblSession" WHERE NOT "IsDeleted"
) ranked
WHERE s."Id" = ranked."Id" AND ranked.copy_number > 1;

CREATE UNIQUE INDEX IF NOT EXISTS ux_tblsession_schedule_slot_active
  ON public."TblSession" ("RecurringScheduleId", "ScheduledDate") WHERE NOT "IsDeleted";
