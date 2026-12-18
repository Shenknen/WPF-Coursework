namespace EquipmentDesk.Core.Services;

public enum LoanStateFilter
{
    All,
    Open,
    Closed,
    Overdue
}

public sealed record LoanFilter(
    string? SearchText = null,
    LoanStateFilter State = LoanStateFilter.All);
