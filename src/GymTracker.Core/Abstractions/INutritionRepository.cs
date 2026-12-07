using GymTracker.Core.Body;
using GymTracker.Core.Common;
using GymTracker.Core.Entities;

namespace GymTracker.Core.Abstractions;

public sealed record RemoteFood(Food Food, IReadOnlyList<FoodServing> Servings);

public sealed record FoodHit(Food Food, int TimesLogged);

public sealed record DayNutrition(DateTime Day, IReadOnlyList<FoodLog> Logs, IReadOnlyList<WaterLog> Water, NutritionGoal Goal);

public interface INutritionRepository
{
    /// <summary>Búsqueda local: todas las palabras deben aparecer en nombre o marca. Los más usados primero.</summary>
    Task<Result<IReadOnlyList<FoodHit>>> SearchLocalAsync(string text, int limit = 50);
    /// <summary>Alimentos más registrados (HU-D3).</summary>
    Task<Result<IReadOnlyList<FoodHit>>> FrequentAsync(int limit = 20);
    Task<Result<Food>> GetFoodAsync(Guid id);
    /// <summary>Guarda un alimento. Si viene de USDA/OFF y ya hay copia local, devuelve esa copia.</summary>
    Task<Result<Food>> SaveFoodAsync(Food food, IReadOnlyList<FoodServing>? servings = null);
    Task<Result<IReadOnlyList<FoodServing>>> ServingsAsync(Guid foodId);
    Task<Result> DeleteFoodAsync(Guid foodId);

    Task<Result<DayNutrition>> GetDayAsync(DateTime day);
    Task<Result<FoodLog>> GetLogAsync(Guid logId);
    Task<Result<FoodLog>> SaveLogAsync(FoodLog log);
    Task<Result> DeleteLogAsync(Guid logId);
    /// <summary>Copia las líneas de una comida de un día a otro ("copiar de ayer"). Devuelve cuántas.</summary>
    Task<Result<int>> CopyMealAsync(DateTime fromDay, Meal fromMeal, DateTime toDay, Meal toMeal);

    Task<Result<WaterLog>> AddWaterAsync(DateTime day, double ml);
    /// <summary>Quita el último vaso del día.</summary>
    Task<Result> UndoWaterAsync(DateTime day);

    /// <summary>Kcal totales por día entre dos días (incluidos). Solo los días con algo registrado.</summary>
    Task<Result<IReadOnlyList<DailyPoint>>> DailyKcalAsync(DateTime from, DateTime to);

    Task<Result<NutritionGoal>> CurrentGoalAsync(DateTime day);
    /// <summary>Guarda los objetivos a partir de un día (si ya hay uno ese día, lo reemplaza).</summary>
    Task<Result<NutritionGoal>> SaveGoalAsync(NutritionGoal goal);
}

/// <summary>Fuente remota de alimentos (USDA, Open Food Facts). Solo se consulta al pulsar "Buscar".</summary>
public interface IRemoteFoodSource
{
    string Name { get; }
    Task<Result<IReadOnlyList<RemoteFood>>> SearchAsync(string query, CancellationToken ct = default);
}
