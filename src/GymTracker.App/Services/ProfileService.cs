using GymTracker.Core.Abstractions;
using GymTracker.Core.Common;
using GymTracker.Core.Entities;

namespace GymTracker.App.Services;

/// <summary>Perfil único del MVP. Si aún no existe, devuelve uno nuevo sin guardar (unidades métricas).</summary>
public sealed class ProfileService(IRepository<UserProfile> repo)
{
    public async Task<UserProfile> GetAsync()
    {
        var result = await repo.ListAsync();
        return result.IsSuccess ? result.Value!.FirstOrDefault() ?? new UserProfile() : new UserProfile();
    }

    public Task<Result<UserProfile>> SaveAsync(UserProfile profile) => repo.SaveAsync(profile);
}
