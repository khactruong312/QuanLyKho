using Microsoft.AspNetCore.Identity;

namespace QuanLyKhoKCN.Security;

public sealed class VietnameseIdentityErrorDescriber : IdentityErrorDescriber
{
    private static IdentityError Error(string code, string description) => new() { Code = code, Description = description };
    public override IdentityError DefaultError() => Error(nameof(DefaultError), "Không thể hoàn tất thao tác tài khoản. Vui lòng thử lại.");
    public override IdentityError ConcurrencyFailure() => Error(nameof(ConcurrencyFailure), "Tài khoản vừa được cập nhật. Hãy tải lại trang rồi thử lại.");
    public override IdentityError PasswordMismatch() => Error(nameof(PasswordMismatch), "Mật khẩu hiện tại không đúng.");
    public override IdentityError InvalidToken() => Error(nameof(InvalidToken), "Yêu cầu đặt lại mật khẩu không còn hợp lệ. Hãy tải lại trang.");
    public override IdentityError InvalidUserName(string? userName) => Error(nameof(InvalidUserName), "Tên đăng nhập chỉ được dùng chữ cái không dấu, số và các ký tự - . _ @ +.");
    public override IdentityError InvalidEmail(string? email) => Error(nameof(InvalidEmail), "Địa chỉ email không hợp lệ.");
    public override IdentityError DuplicateUserName(string userName) => Error(nameof(DuplicateUserName), "Tên đăng nhập đã được sử dụng.");
    public override IdentityError DuplicateEmail(string email) => Error(nameof(DuplicateEmail), "Email đã được sử dụng.");
    public override IdentityError InvalidRoleName(string? role) => Error(nameof(InvalidRoleName), "Vai trò không hợp lệ.");
    public override IdentityError DuplicateRoleName(string role) => Error(nameof(DuplicateRoleName), "Vai trò đã tồn tại.");
    public override IdentityError UserAlreadyHasPassword() => Error(nameof(UserAlreadyHasPassword), "Tài khoản đã có mật khẩu.");
    public override IdentityError UserLockoutNotEnabled() => Error(nameof(UserLockoutNotEnabled), "Tài khoản chưa bật bảo vệ khóa đăng nhập.");
    public override IdentityError UserAlreadyInRole(string role) => Error(nameof(UserAlreadyInRole), "Tài khoản đã có vai trò này.");
    public override IdentityError UserNotInRole(string role) => Error(nameof(UserNotInRole), "Tài khoản chưa có vai trò này.");
    public override IdentityError PasswordTooShort(int length) => Error(nameof(PasswordTooShort), $"Mật khẩu phải có ít nhất {length} ký tự.");
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => Error(nameof(PasswordRequiresUniqueChars), $"Mật khẩu phải có ít nhất {uniqueChars} ký tự khác nhau.");
    public override IdentityError PasswordRequiresNonAlphanumeric() => Error(nameof(PasswordRequiresNonAlphanumeric), "Mật khẩu phải có ký tự đặc biệt.");
    public override IdentityError PasswordRequiresDigit() => Error(nameof(PasswordRequiresDigit), "Mật khẩu phải có chữ số.");
    public override IdentityError PasswordRequiresLower() => Error(nameof(PasswordRequiresLower), "Mật khẩu phải có chữ thường.");
    public override IdentityError PasswordRequiresUpper() => Error(nameof(PasswordRequiresUpper), "Mật khẩu phải có chữ hoa.");
}

public sealed class BoundedPasswordValidator : IPasswordValidator<Models.Entities.ApplicationUser>
{
    public Task<IdentityResult> ValidateAsync(UserManager<Models.Entities.ApplicationUser> manager,
        Models.Entities.ApplicationUser user, string? password)
        => Task.FromResult(password?.Length > 128
            ? IdentityResult.Failed(new IdentityError { Code = "PasswordTooLong", Description = "Mật khẩu không được vượt quá 128 ký tự." })
            : IdentityResult.Success);
}
