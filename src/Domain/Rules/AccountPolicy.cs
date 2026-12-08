using System.Net.Mail;

namespace Domain.Rules;

/// <summary>Checked account details: name and email trimmed, phone as digits only (null when not given).</summary>
public sealed record AccountDetails(string FullName, string Email, string? Phone);

/// <summary>
/// Account rules (A-19, profile, password). Four roles: Admin (system and business settings, accounts), Accountant (contracts, deposits,
/// settlements, payment issues), Manager (operates events), Customer (only from signing an event). Emails are unique; accounts are locked,
/// never deleted; nobody changes their own role or locks themselves; the last active Admin is never demoted nor locked; a Manager with open
/// events can be neither locked nor moved to another role.
/// </summary>
public static class AccountPolicy
{
    public const string Customer = "Customer";
    public const string Manager = "Manager";
    public const string Accountant = "Accountant";
    public const string Admin = "Admin";
    public static readonly IReadOnlyList<string> StaffRoles = [Manager, Accountant, Admin];
    public static readonly IReadOnlyList<string> AllRoles = [Admin, Accountant, Manager, Customer];

    /// <summary>A staff role from the account form, trimmed. Customer accounts only come from signing an event.</summary>
    public static string ParseStaffRole(string? role)
    {
        var value = role?.Trim() ?? "";
        if (!StaffRoles.Contains(value))
            throw new BusinessRuleException("Chỉ tạo được tài khoản Admin, Kế toán hoặc Quản lý. Tài khoản khách hàng được tạo khi lập hợp đồng.");
        return value;
    }

    /// <summary>
    /// Roles move between staff roles only; never on one's own account; never for a Manager with open events; never taking away the last active
    /// Admin (<paramref name="otherActiveAdmins"/> excludes the account itself).
    /// </summary>
    public static void EnsureCanChangeRole(string currentRole, string newRole, bool isSelf, int openEvents, int otherActiveAdmins = 1)
    {
        if (currentRole == newRole) return;
        if (currentRole == Customer || newRole == Customer || !StaffRoles.Contains(newRole))
            throw new BusinessRuleException("Chỉ đổi được vai trò giữa Admin, Kế toán và Quản lý; tài khoản khách hàng giữ nguyên vai trò.");
        if (isSelf) throw new BusinessRuleException("Bạn không thể tự đổi vai trò của chính mình.");
        if (currentRole == Manager && openEvents > 0)
            throw new BusinessRuleException($"Quản lý đang phụ trách {openEvents} sự kiện chưa đóng nên không thể đổi vai trò.");
        if (currentRole == Admin && otherActiveAdmins < 1)
            throw new BusinessRuleException("Đây là Admin cuối cùng đang hoạt động. Hãy cấp quyền Admin cho người khác trước.");
    }

    public static void EnsureCanLock(string role, bool isSelf, int openEvents, int otherActiveAdmins = 1)
    {
        if (isSelf) throw new BusinessRuleException("Bạn không thể tự khóa tài khoản của chính mình.");
        if (role == Manager && openEvents > 0)
            throw new BusinessRuleException($"Quản lý đang phụ trách {openEvents} sự kiện chưa đóng. Hãy hoàn tất hoặc chuyển sự kiện trước khi khóa.");
        if (role == Admin && otherActiveAdmins < 1)
            throw new BusinessRuleException("Đây là Admin cuối cùng đang hoạt động nên không thể khóa.");
    }
    public const int MinPasswordLength = 8;

    /// <summary>An optional phone, normalized and checked by <see cref="PhonePolicy"/>.</summary>
    public static string? PhoneDigits(string? phone) => PhonePolicy.Optional(phone);

    public static AccountDetails ValidateDetails(string? fullName, string? email, string? phone)
    {
        var name = fullName?.Trim() ?? "";
        if (name.Length is < 1 or > 100) throw new BusinessRuleException("Họ tên là bắt buộc và tối đa 100 ký tự.");
        var address = email?.Trim() ?? "";
        if (address.Length > 100 || !MailAddress.TryCreate(address, out var parsed) || parsed.Address != address || !address.Contains('.', StringComparison.Ordinal))
            throw new BusinessRuleException("Email không hợp lệ.");
        return new AccountDetails(name, address, PhoneDigits(phone));
    }

    public static void EnsureEmailFree(bool taken)
    {
        if (taken) throw new BusinessRuleException("Email đã được dùng cho tài khoản khác.");
    }

    /// <summary>The profile name a user writes for themselves. Returns it trimmed.</summary>
    public static string ValidateProfileName(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName) || fullName.Length > 100) throw new BusinessRuleException("Họ tên không hợp lệ.");
        return fullName.Trim();
    }

    /// <summary>A new password: at least 8 characters, typed twice the same, different from the current one.</summary>
    public static void ValidateNewPassword(string? current, string? next, string? confirm)
    {
        if (string.IsNullOrEmpty(current) || string.IsNullOrEmpty(next) || next.Length < MinPasswordLength || next != confirm)
            throw new BusinessRuleException("Mật khẩu mới phải dài ít nhất 8 ký tự và hai lần nhập phải trùng nhau.");
        if (next == current) throw new BusinessRuleException("Mật khẩu mới không được trùng với mật khẩu hiện tại.");
    }
}
