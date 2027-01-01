using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KiryanaPOS.Contracts.Setup;
using KiryanaPOS.Desktop.Services;

namespace KiryanaPOS.Desktop.ViewModels;

public sealed partial class CashierPermissionOption : ObservableObject
{
    public CashierPermissionOption(PermissionDto permission, bool isGranted)
    {
        Permission = permission;
        IsGranted = isGranted;
    }

    public PermissionDto Permission { get; }

    [ObservableProperty]
    private bool _isGranted;
}

public partial class UsersViewModel : PageViewModel
{
    public UsersViewModel(ApiClient api) : base(api) { }

    public override string PageTitleKey => "Users.Title";

    public ObservableCollection<ManagedUserDto> Users { get; } = [];

    public ObservableCollection<CashierPermissionOption> Permissions { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSelectedUserInactive), nameof(IsSelectedUserCashier),
        nameof(IsSelectedUserActiveCashier), nameof(IsSelectedUserInactiveCashier), nameof(IsSelectedUserOwner))]
    private ManagedUserDto? _selectedUser;

    public bool IsSelectedUserInactive => SelectedUser is { IsActive: false };

    public bool IsSelectedUserCashier => SelectedUser is { Role: "Cashier" };

    public bool IsSelectedUserActiveCashier => SelectedUser is { Role: "Cashier", IsActive: true };

    public bool IsSelectedUserInactiveCashier => SelectedUser is { Role: "Cashier", IsActive: false };

    public bool IsSelectedUserOwner => SelectedUser is { Role: "Owner" };

    [ObservableProperty]
    private string _newUserName = string.Empty;

    [ObservableProperty]
    private string _newFullName = string.Empty;

    [ObservableProperty]
    private string _newPassword = string.Empty;

    [ObservableProperty]
    private string _resetPasswordText = string.Empty;

    [ObservableProperty]
    private string _discountLimitText = "0";

    partial void OnSelectedUserChanged(ManagedUserDto? value)
    {
        DiscountLimitText = (value?.MaximumDiscountPercent ?? 0).ToString(CultureInfo.InvariantCulture);
        _ = LoadPermissionsAsync(value);
    }

    public override Task LoadAsync() => RunAsync(LoadUsersCoreAsync);

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(LoadUsersCoreAsync);

    [RelayCommand]
    private Task CreateCashierAsync() => RunAsync(async () =>
    {
        var user = await Api.CreateCashierAsync(new CreateCashierRequest(NewUserName, NewFullName, NewPassword));
        Users.Add(user);
        SelectedUser = user;
        NewUserName = string.Empty;
        NewFullName = string.Empty;
        NewPassword = string.Empty;
        NotifyDataChanged();
    });

    [RelayCommand]
    private Task SavePermissionsAsync() => RunAsync(async () =>
    {
        if (SelectedUser is null || SelectedUser.Role != "Cashier") return;
        if (!int.TryParse(DiscountLimitText, NumberStyles.None, CultureInfo.InvariantCulture, out var discountLimit)
            || discountLimit is < 0 or > 100)
        {
            ShowErrorKey("Users.DiscountLimitInvalid");
            return;
        }
        var user = await Api.SetCashierPermissionsAsync(SelectedUser.UserId,
            new CashierPermissionRequest(Permissions.Where(x => x.IsGranted).Select(x => x.Permission.Code).ToArray(), discountLimit));
        ReplaceUser(user);
        ShowStatusKey("Users.PermissionsSaved");
        NotifyDataChanged();
    });

    [RelayCommand]
    private Task ToggleActiveAsync() => RunAsync(async () =>
    {
        if (SelectedUser is null || SelectedUser.Role != "Cashier") return;
        var user = await Api.SetCashierActiveAsync(SelectedUser.UserId, !SelectedUser.IsActive);
        ReplaceUser(user);
        ShowStatusKey(user.IsActive ? "Users.Activated" : "Users.Deactivated");
        NotifyDataChanged();
    });

    [RelayCommand]
    private Task ResetPasswordAsync() => RunAsync(async () =>
    {
        if (SelectedUser is null || SelectedUser.Role != "Cashier") return;
        await Api.ResetCashierPasswordAsync(SelectedUser.UserId, new ResetCashierPasswordRequest(ResetPasswordText));
        ResetPasswordText = string.Empty;
        ShowStatusKey("Users.PasswordReset");
        NotifyDataChanged();
    });

    private async Task LoadUsersCoreAsync()
    {
        var users = await Api.GetUsersAsync();
        Users.Clear();
        foreach (var user in users) Users.Add(user);
        if (SelectedUser is null || Users.All(x => x.UserId != SelectedUser.UserId))
            SelectedUser = Users.FirstOrDefault(x => x.Role == "Cashier") ?? Users.FirstOrDefault();
        else SelectedUser = Users.Single(x => x.UserId == SelectedUser.UserId);
    }

    private async Task LoadPermissionsAsync(ManagedUserDto? user)
    {
        if (user is null || user.Role != "Cashier")
        {
            Permissions.Clear();
            return;
        }

        try
        {
            var permissions = await Api.GetPermissionsAsync();
            Permissions.Clear();
            foreach (var permission in permissions.OrderBy(x => x.Module).ThenBy(x => x.Name))
                Permissions.Add(new CashierPermissionOption(permission, user.GrantedPermissions.Contains(permission.Code, StringComparer.Ordinal)));
        }
        catch (Exception exception) { ShowError(exception); }
    }

    private void ReplaceUser(ManagedUserDto user)
    {
        var index = Users.ToList().FindIndex(x => x.UserId == user.UserId);
        if (index >= 0) Users[index] = user;
        SelectedUser = user;
    }
}
