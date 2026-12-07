using GymTracker.Core.Abstractions;
using GymTracker.Core.Common;
using GymTracker.Core.Entities;
using GymTracker.Core.Training;

namespace GymTracker.Data.Training;

public sealed class ExerciseRepository(AppDatabase db, IClock clock)
    : SqliteRepository<Exercise>(db, clock), IExerciseRepository
{
    private sealed class SummaryRow
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
        public ExerciseType Type { get; set; }
        public string Equipment { get; set; } = "";
        public string? PrimaryMuscles { get; set; }
        public bool IsCustom { get; set; }
        public string? MediaId { get; set; }
    }

    private sealed class MuscleRow
    {
        public Guid MuscleGroupId { get; set; }
        public MuscleRole Role { get; set; }
    }

    public Task<Result<IReadOnlyList<ExerciseSummary>>> SearchAsync(ExerciseFilter filter) =>
        Run<IReadOnlyList<ExerciseSummary>>(async c =>
        {
            var sql = new System.Text.StringBuilder($"""
                SELECT e.Id, e.Name, e.Type, e.Equipment, e.IsCustom,
                  (SELECT group_concat(m.Name, ', ') FROM ExerciseMuscle em
                     JOIN MuscleGroup m ON m.Id = em.MuscleGroupId
                    WHERE em.ExerciseId = e.Id AND em.Role = 0 AND em.DeletedAt IS NULL) AS PrimaryMuscles,
                  CASE WHEN e.Source = '{Exercise.DatasetSource}' THEN e.SourceId
                       ELSE (SELECT p.SourceId FROM Exercise p WHERE p.Id = e.ParentExerciseId AND p.Source = '{Exercise.DatasetSource}') END AS MediaId
                FROM Exercise e
                WHERE e.DeletedAt IS NULL
                """);
            var args = new List<object>();

            // Cada palabra (en español o inglés) debe aparecer en el nombre, la zona, el equipo o un músculo.
            // Las palabras en español se amplían con su traducción (ExerciseSearch): sentadilla → squat.
            foreach (var group in ExerciseSearch.Terms(filter.Text))
            {
                var any = new List<string>();
                foreach (var term in group)
                {
                    var like = "%" + term.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
                    any.Add("e.Name LIKE ? ESCAPE '\\' OR e.BodyPart LIKE ? ESCAPE '\\' OR e.Equipment LIKE ? ESCAPE '\\'" +
                            " OR EXISTS (SELECT 1 FROM ExerciseMuscle em2 JOIN MuscleGroup m2 ON m2.Id = em2.MuscleGroupId" +
                            " WHERE em2.ExerciseId = e.Id AND em2.DeletedAt IS NULL AND m2.Name LIKE ? ESCAPE '\\')");
                    args.Add(like); args.Add(like); args.Add(like); args.Add(like);
                }
                sql.Append(" AND (").Append(string.Join(" OR ", any)).Append(')');
            }
            if (filter.MuscleGroupId is { } muscle)
            {
                sql.Append(" AND EXISTS (SELECT 1 FROM ExerciseMuscle em WHERE em.ExerciseId = e.Id AND em.MuscleGroupId = ? AND em.DeletedAt IS NULL)");
                args.Add(muscle);
            }
            if (!string.IsNullOrEmpty(filter.Equipment)) { sql.Append(" AND e.Equipment = ?"); args.Add(filter.Equipment); }
            if (filter.Type is { } type) { sql.Append(" AND e.Type = ?"); args.Add((int)type); }
            if (filter.OnlyCustom) sql.Append(" AND e.IsCustom = 1");
            sql.Append(" ORDER BY e.IsCustom DESC, e.Name COLLATE NOCASE LIMIT ?");
            args.Add(filter.Limit);

            var rows = await c.QueryAsync<SummaryRow>(sql.ToString(), args.ToArray());
            IReadOnlyList<ExerciseSummary> result = rows
                .Select(r => new ExerciseSummary(r.Id, r.Name, r.Type, r.Equipment, r.PrimaryMuscles ?? "", r.IsCustom, r.MediaId ?? ""))
                .ToList();
            return Result<IReadOnlyList<ExerciseSummary>>.Ok(result);
        });

    public Task<Result<IReadOnlyList<ExerciseMuscleInfo>>> GetMusclesAsync(Guid exerciseId) =>
        Run<IReadOnlyList<ExerciseMuscleInfo>>(async c =>
        {
            var links = await c.QueryAsync<MuscleRow>(
                "SELECT MuscleGroupId, Role FROM ExerciseMuscle WHERE ExerciseId = ? AND DeletedAt IS NULL", exerciseId);
            var muscles = (await c.Table<MuscleGroup>().ToListAsync()).ToDictionary(m => m.Id);
            IReadOnlyList<ExerciseMuscleInfo> result = links
                .Where(l => muscles.ContainsKey(l.MuscleGroupId))
                .Select(l => new ExerciseMuscleInfo(muscles[l.MuscleGroupId], l.Role))
                .OrderBy(i => i.Role).ThenBy(i => i.Muscle.SortOrder)
                .ToList();
            return Result<IReadOnlyList<ExerciseMuscleInfo>>.Ok(result);
        });

    public Task<Result<IReadOnlyList<string>>> ListEquipmentAsync() =>
        Run<IReadOnlyList<string>>(async c =>
        {
            var rows = await c.QueryScalarsAsync<string>(
                "SELECT DISTINCT Equipment FROM Exercise WHERE DeletedAt IS NULL AND Equipment <> '' ORDER BY Equipment COLLATE NOCASE");
            return Result<IReadOnlyList<string>>.Ok(rows);
        });

    public Task<Result<int>> CountAsync() =>
        Run(async c => Result<int>.Ok(await c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Exercise WHERE DeletedAt IS NULL")));

    public Task<Result<Exercise>> SaveWithMusclesAsync(Exercise exercise, IEnumerable<Guid> primary, IEnumerable<Guid> secondary) =>
        Run(async c =>
        {
            var primaryIds = primary.Distinct().ToList();
            var secondaryIds = secondary.Distinct().Except(primaryIds).ToList();
            var now = _clock.UtcNow;
            await c.RunInTransactionAsync(conn =>
            {
                Upsert(conn, exercise, now);
                var current = conn.Query<ExerciseMuscle>(
                    "SELECT * FROM ExerciseMuscle WHERE ExerciseId = ? AND DeletedAt IS NULL", exercise.Id);
                var wanted = primaryIds.Select(id => (id, MuscleRole.Primary))
                    .Concat(secondaryIds.Select(id => (id, MuscleRole.Secondary)))
                    .ToHashSet();

                foreach (var link in current)
                    if (!wanted.Remove((link.MuscleGroupId, link.Role)))
                        MarkDeleted<ExerciseMuscle>(conn, link.Id, deleted: true, now);

                foreach (var (muscleId, role) in wanted)
                    Upsert(conn, new ExerciseMuscle { ExerciseId = exercise.Id, MuscleGroupId = muscleId, Role = role }, now);
            });
            return Result<Exercise>.Ok(exercise);
        });
}
