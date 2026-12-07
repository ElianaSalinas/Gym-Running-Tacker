using System.Text;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Body;
using GymTracker.Core.Common;
using GymTracker.Core.Entities;
using GymTracker.Core.Nutrition;
using SQLite;

namespace GymTracker.Data.Nutrition;

/// <summary>Alimentos, diario de comidas, agua y objetivos (módulo 5).</summary>
public sealed class NutritionRepository(AppDatabase db, IClock clock)
    : SqliteRepository<Food>(db, clock), INutritionRepository
{
    private sealed class HitRow
    {
        public Guid Id { get; set; }
        public int Times { get; set; }
    }

    public Task<Result<IReadOnlyList<FoodHit>>> SearchLocalAsync(string text, int limit = 50) =>
        Run<IReadOnlyList<FoodHit>>(async c =>
        {
            var sql = new StringBuilder("""
                SELECT f.Id, (SELECT COUNT(*) FROM FoodLog l WHERE l.FoodId = f.Id AND l.DeletedAt IS NULL) AS Times
                FROM Food f WHERE f.DeletedAt IS NULL
                """);
            var args = new List<object>();
            foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                sql.Append(" AND (f.Name LIKE ? ESCAPE '\\' OR f.Brand LIKE ? ESCAPE '\\' OR f.Barcode = ?)");
                var like = "%" + word.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
                args.AddRange([like, like, word]);
            }
            sql.Append(" ORDER BY Times DESC, f.Name COLLATE NOCASE LIMIT ?");
            args.Add(limit);
            return Result<IReadOnlyList<FoodHit>>.Ok(await Hits(c, sql.ToString(), args.ToArray()));
        });

    public Task<Result<IReadOnlyList<FoodHit>>> FrequentAsync(int limit = 20) =>
        Run<IReadOnlyList<FoodHit>>(async c =>
            Result<IReadOnlyList<FoodHit>>.Ok(await Hits(c, """
                SELECT f.Id, COUNT(l.Id) AS Times FROM Food f JOIN FoodLog l ON l.FoodId = f.Id
                WHERE f.DeletedAt IS NULL AND l.DeletedAt IS NULL
                GROUP BY f.Id ORDER BY Times DESC, MAX(l.LoggedAt) DESC LIMIT ?
                """, limit)));

    private static async Task<IReadOnlyList<FoodHit>> Hits(SQLiteAsyncConnection c, string sql, params object[] args)
    {
        var rows = await c.QueryAsync<HitRow>(sql, args);
        var list = new List<FoodHit>();
        foreach (var r in rows)
            if (await c.FindAsync<Food>(r.Id) is { } food) list.Add(new FoodHit(food, r.Times));
        return list;
    }

    public Task<Result<Food>> GetFoodAsync(Guid id) => GetAsync(id);

    public Task<Result<Food>> SaveFoodAsync(Food food, IReadOnlyList<FoodServing>? servings = null) =>
        Run(async c =>
        {
            // Los datos remotos a veces traen redondeos raros: solo se valida lo escrito a mano.
            if (food.Source == FoodSource.Manual && NutritionMath.Validate(food) is { } error) return Result<Food>.Fail(error);
            var now = _clock.UtcNow;
            var saved = food;
            await c.RunInTransactionAsync(conn =>
            {
                // Un alimento remoto ya guardado no se duplica: se usa la copia local (que pudo corregirse).
                if (food.Source != FoodSource.Manual && !string.IsNullOrEmpty(food.SourceId) && conn.Find<Food>(food.Id) is null)
                {
                    var existing = conn.Query<Food>("SELECT * FROM Food WHERE Source = ? AND SourceId = ? AND DeletedAt IS NULL LIMIT 1",
                        (int)food.Source, food.SourceId).FirstOrDefault();
                    if (existing is not null) { saved = existing; return; }
                }
                Upsert(conn, food, now);
                if (servings is null) return;

                foreach (var old in conn.Query<FoodServing>("SELECT * FROM FoodServing WHERE FoodId = ? AND DeletedAt IS NULL", food.Id))
                    if (servings.All(s => s.Id != old.Id))
                        MarkDeleted<FoodServing>(conn, old.Id, deleted: true, now);
                foreach (var s in servings.Where(s => s.Grams > 0 && !string.IsNullOrWhiteSpace(s.Label)))
                {
                    s.FoodId = food.Id;
                    Upsert(conn, s, now);
                }
            });
            return Result<Food>.Ok(saved);
        });

    public Task<Result<IReadOnlyList<FoodServing>>> ServingsAsync(Guid foodId) =>
        Run<IReadOnlyList<FoodServing>>(async c =>
            Result<IReadOnlyList<FoodServing>>.Ok(await c.QueryAsync<FoodServing>(
                "SELECT * FROM FoodServing WHERE FoodId = ? AND DeletedAt IS NULL ORDER BY Grams", foodId)));

    public Task<Result> DeleteFoodAsync(Guid foodId) => DeleteAsync(foodId);

    public Task<Result<DayNutrition>> GetDayAsync(DateTime day) =>
        Run(async c =>
        {
            var d = NutritionMath.DayKey(day);
            var logs = await c.QueryAsync<FoodLog>("SELECT * FROM FoodLog WHERE Day = ? AND DeletedAt IS NULL ORDER BY Meal, LoggedAt", d);
            var water = await c.QueryAsync<WaterLog>("SELECT * FROM WaterLog WHERE Day = ? AND DeletedAt IS NULL ORDER BY LoggedAt", d);
            var goal = await GoalAsync(c, d);
            return Result<DayNutrition>.Ok(new DayNutrition(d, logs, water, goal));
        });

    public Task<Result<IReadOnlyList<DailyPoint>>> DailyKcalAsync(DateTime from, DateTime to) =>
        Run<IReadOnlyList<DailyPoint>>(async c =>
        {
            var logs = await c.QueryAsync<FoodLog>("SELECT * FROM FoodLog WHERE Day >= ? AND Day <= ? AND DeletedAt IS NULL",
                NutritionMath.DayKey(from), NutritionMath.DayKey(to));
            return Result<IReadOnlyList<DailyPoint>>.Ok(logs
                .GroupBy(l => DateOnly.FromDateTime(l.Day))
                .Select(g => new DailyPoint(g.Key, g.Sum(l => l.Kcal)))
                .OrderBy(p => p.Date)
                .ToList());
        });

    public Task<Result<FoodLog>> GetLogAsync(Guid logId) =>
        Run(async c => await c.FindAsync<FoodLog>(logId) is { IsDeleted: false } log
            ? Result<FoodLog>.Ok(log)
            : Result<FoodLog>.Fail("La línea no existe."));

    public Task<Result<FoodLog>> SaveLogAsync(FoodLog log) =>
        Run(async c =>
        {
            if (log.Quantity <= 0 || log.Grams <= 0) return Result<FoodLog>.Fail("La cantidad debe ser mayor que 0.");
            if (log.Grams > 10000) return Result<FoodLog>.Fail("La cantidad es demasiado grande (más de 10 kg).");
            var now = _clock.UtcNow;
            log.Day = NutritionMath.DayKey(log.Day);
            if (log.LoggedAt == default) log.LoggedAt = now;
            await c.RunInTransactionAsync(conn => Upsert(conn, log, now));
            return Result<FoodLog>.Ok(log);
        });

    public Task<Result> DeleteLogAsync(Guid logId) =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            var found = false;
            await c.RunInTransactionAsync(conn => found = MarkDeleted<FoodLog>(conn, logId, deleted: true, now));
            return found ? Result.Ok() : Result.Fail("La línea no existe.");
        });

    public Task<Result<int>> CopyMealAsync(DateTime fromDay, Meal fromMeal, DateTime toDay, Meal toMeal) =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            var count = 0;
            await c.RunInTransactionAsync(conn =>
            {
                foreach (var l in conn.Query<FoodLog>("SELECT * FROM FoodLog WHERE Day = ? AND Meal = ? AND DeletedAt IS NULL ORDER BY LoggedAt",
                             NutritionMath.DayKey(fromDay), (int)fromMeal))
                {
                    Upsert(conn, new FoodLog
                    {
                        Day = NutritionMath.DayKey(toDay), Meal = toMeal, FoodId = l.FoodId, FoodName = l.FoodName,
                        Quantity = l.Quantity, Unit = l.Unit, Grams = l.Grams,
                        Kcal = l.Kcal, Protein = l.Protein, Carbs = l.Carbs, Fat = l.Fat,
                        Fiber = l.Fiber, Sugar = l.Sugar, SodiumMg = l.SodiumMg, LoggedAt = now,
                    }, now);
                    count++;
                }
            });
            return Result<int>.Ok(count);
        });

    public Task<Result<WaterLog>> AddWaterAsync(DateTime day, double ml) =>
        Run(async c =>
        {
            if (ml is <= 0 or > 5000) return Result<WaterLog>.Fail("La cantidad de agua va de 1 a 5.000 ml.");
            var now = _clock.UtcNow;
            var log = new WaterLog { Day = NutritionMath.DayKey(day), LoggedAt = now, Ml = ml };
            await c.RunInTransactionAsync(conn => Upsert(conn, log, now));
            return Result<WaterLog>.Ok(log);
        });

    public Task<Result> UndoWaterAsync(DateTime day) =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            var found = false;
            await c.RunInTransactionAsync(conn =>
            {
                var last = conn.Query<WaterLog>("SELECT * FROM WaterLog WHERE Day = ? AND DeletedAt IS NULL ORDER BY LoggedAt DESC, CreatedAt DESC LIMIT 1",
                    NutritionMath.DayKey(day)).FirstOrDefault();
                if (last is not null) found = MarkDeleted<WaterLog>(conn, last.Id, deleted: true, now);
            });
            return found ? Result.Ok() : Result.Fail("No hay agua registrada ese día.");
        });

    public Task<Result<NutritionGoal>> CurrentGoalAsync(DateTime day) =>
        Run(async c => Result<NutritionGoal>.Ok(await GoalAsync(c, NutritionMath.DayKey(day))));

    public Task<Result<NutritionGoal>> SaveGoalAsync(NutritionGoal goal) =>
        Run(async c =>
        {
            if (goal.Kcal is < 500 or > 10000) return Result<NutritionGoal>.Fail("Las kcal diarias van de 500 a 10.000.");
            if (goal.ProteinG < 0 || goal.CarbsG < 0 || goal.FatG < 0) return Result<NutritionGoal>.Fail("Los macros no pueden ser negativos.");
            if (goal.WaterMl is < 0 or > 10000) return Result<NutritionGoal>.Fail("El agua va de 0 a 10.000 ml.");
            var now = _clock.UtcNow;
            goal.EffectiveFrom = NutritionMath.DayKey(goal.EffectiveFrom);
            await c.RunInTransactionAsync(conn =>
            {
                // Un cambio el mismo día reemplaza al anterior; los de días previos quedan como historial.
                foreach (var same in conn.Query<NutritionGoal>("SELECT * FROM NutritionGoal WHERE EffectiveFrom = ? AND DeletedAt IS NULL AND Id <> ?",
                             goal.EffectiveFrom, goal.Id))
                    MarkDeleted<NutritionGoal>(conn, same.Id, deleted: true, now);
                Upsert(conn, goal, now);
            });
            return Result<NutritionGoal>.Ok(goal);
        });

    private static async Task<NutritionGoal> GoalAsync(SQLiteAsyncConnection c, DateTime day) =>
        NutritionMath.GoalFor(await c.QueryAsync<NutritionGoal>(
            "SELECT * FROM NutritionGoal WHERE EffectiveFrom <= ? AND DeletedAt IS NULL ORDER BY EffectiveFrom DESC LIMIT 5", day), day);
}
