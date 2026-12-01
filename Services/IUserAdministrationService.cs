using QuanLyKhoKCN.Models.ViewModels;

namespace QuanLyKhoKCN.Services;

public sealed record UserOperationResult(bool Succeeded, string? UserId, IReadOnlyList<string> Errors, bool NotFound = false, bool Conflict = false)
{
    public static UserOperationResult Success(string id) => new(true, id, []);
    public static UserOperationResult Failure(params string[] errors) => new(false, null, errors);
}

public interface IUserAdministrationService
{
    Task<UserListViewModel> ListAsync(string? search, string? role, bool? isActive, int page, CancellationToken cancellationToken = default);
    Task<UserCreateViewModel> GetCreateAsync(CancellationToken cancellationToken = default);
    Task<UserEditViewModel?> GetEditAsync(string id, CancellationToken cancellationToken = default);
    Task<UserResetPasswordViewModel?> GetResetPasswordAsync(string id, CancellationToken cancellationToken = default);
    Task PopulateChoicesAsync(UserFormViewModel model, CancellationToken cancellationToken = default);
    Task<UserOperationResult> CreateAsync(UserCreateViewModel model, CancellationToken cancellationToken = default);
    Task<UserOperationResult> EditAsync(UserEditViewModel model, CancellationToken cancellationToken = default);
    Task<UserOperationResult> ResetPasswordAsync(UserResetPasswordViewModel model, CancellationToken cancellationToken = default);
}
