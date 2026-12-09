-- Weekly timetable from slides 5, 7, 8 and 10 of Présentation Kineline à PL.
-- DayOfWeek uses .NET numbering (Sunday = 0). Times are local to Brussels.
-- Capacities are provisional values from CoursesController. Coaches are unspecified.
BEGIN;

CREATE TEMP TABLE timetable (
    activity text NOT NULL,
    weekday integer NOT NULL,
    starts_at time NOT NULL,
    capacity integer NOT NULL
) ON COMMIT DROP;

INSERT INTO timetable VALUES
    ('Aquabike', 1, '18:30', 12),
    ('Aquabike', 1, '19:30', 12),
    ('Aquabike', 1, '20:15', 12),
    ('Aquabike', 3, '17:45', 12),
    ('Aquabike', 3, '18:30', 12),
    ('Aquabike', 3, '19:30', 12),
    ('Aquabike', 3, '20:15', 12),
    ('Aquabike', 5, '12:30', 12),
    ('Aquabike', 6, '09:00', 12),
    ('Aquabike', 6, '09:45', 12),
    ('Aquabike', 6, '10:30', 12),
    ('Aquagym', 1, '13:00', 10),
    ('Aquagym', 1, '13:45', 10),
    ('Aquagym', 2, '09:45', 10),
    ('Aquagym', 2, '10:30', 10),
    ('Aquagym', 4, '10:00', 10),
    ('Aquagym', 4, '10:45', 10),
    ('Aquapower', 2, '18:30', 12),
    ('Aquapower', 2, '19:15', 12),
    ('Aquapower', 4, '18:30', 12),
    ('Aquapower', 4, '19:15', 12);

INSERT INTO "Activity" ("Name", "IsActive")
SELECT DISTINCT slot.activity, true
FROM timetable AS slot
WHERE NOT EXISTS (
    SELECT 1 FROM "Activity" AS activity
    WHERE lower(trim(activity."Name")) = lower(slot.activity)
       OR (slot.activity = 'Aquagym' AND lower(trim(activity."Name")) IN ('aquagym seniors', 'aquagym (seniors)'))
)
ORDER BY slot.activity;

DO $$
BEGIN
    IF EXISTS (
        SELECT slot.activity
        FROM (SELECT DISTINCT activity FROM timetable) AS slot
        JOIN "Activity" AS activity
          ON lower(trim(activity."Name")) = lower(slot.activity)
          OR (slot.activity = 'Aquagym' AND lower(trim(activity."Name")) IN ('aquagym seniors', 'aquagym (seniors)'))
        GROUP BY slot.activity
        HAVING count(*) > 1
    ) THEN
        RAISE EXCEPTION 'More than one activity matches a timetable name';
    END IF;
END $$;

INSERT INTO "ActivitySchedule" ("ActivityId", "DayOfWeek", "LocalStartTime", "DurationMinutes", "Capacity")
SELECT activity."Id", slot.weekday, slot.starts_at, 45, slot.capacity
FROM timetable AS slot
JOIN "Activity" AS activity
  ON lower(trim(activity."Name")) = lower(slot.activity)
  OR (slot.activity = 'Aquagym' AND lower(trim(activity."Name")) IN ('aquagym seniors', 'aquagym (seniors)'))
ON CONFLICT ("ActivityId", "DayOfWeek", "LocalStartTime") DO NOTHING;

-- Fédération Wallonie-Bruxelles school calendar: https://www.enseignement.be/calendrier-scolaire
-- The end is exclusive. NULL ActivityIds applies the closure to every activity.
WITH christmas_break AS (
    SELECT TIMESTAMPTZ '2026-12-21 00:00 Europe/Brussels' AS starts_at,
           TIMESTAMPTZ '2027-01-04 00:00 Europe/Brussels' AS ends_at
)
INSERT INTO "ClosurePeriod" ("StartsAtUtc", "EndsAtUtc", "Reason", "ActivityIds")
SELECT starts_at, ends_at, 'Vacances de Noël', NULL
FROM christmas_break
WHERE NOT EXISTS (
    SELECT 1 FROM "ClosurePeriod" AS closure
    WHERE closure."StartsAtUtc" = starts_at AND closure."EndsAtUtc" = ends_at
      AND coalesce(cardinality(closure."ActivityIds"), 0) = 0
);

COMMIT;
