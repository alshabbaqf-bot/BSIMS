namespace BSIMS.ViewModels.Users;

/// <summary>
/// The users page: the list plus the state of its popups. After a refused save the page is
/// shown again with the same popup open, its error and what the admin typed (passwords excepted).
/// </summary>
public sealed class UsersPageViewModel
{
    public required IReadOnlyList<UserListItemViewModel> Users { get; init; }

    /// <summary>Values for the "Add user" popup (empty on a normal visit).</summary>
    public UserCreateInput CreateInput { get; init; } = new();

    /// <summary>The user whose edit popup shows <see cref="EditInput"/> instead of the saved values.</summary>
    public string? EditedUserId { get; init; }
    public UserEditInput? EditInput { get; init; }

    /// <summary>Id of the popup to open when the page loads; null = none.</summary>
    public string? OpenDialogId { get; init; }

    /// <summary>Why the last save was refused; shown inside the open popup.</summary>
    public string? DialogError { get; init; }

    /// <summary>Element id of the "Add user" popup.</summary>
    public const string CreateDialogId = "create-user";

    /// <summary>Element id of a user's edit popup.</summary>
    public static string EditDialogId(string userId) => $"edit-{userId}";
}