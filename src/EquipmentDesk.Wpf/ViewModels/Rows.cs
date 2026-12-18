using EquipmentDesk.Core.Models;
using EquipmentDesk.Core.Services;

namespace EquipmentDesk.Wpf.ViewModels;

/// <summary>
/// Строка таблицы оборудования. Отдельная запись нужна, чтобы в XAML
/// показывать русский текст вместо enum и уже готовые даты.
/// </summary>
public sealed record EquipmentRow(
    int Id,
    string InventoryNumber,
    string Name,
    string CategoryName,
    string StateText,
    string AvailabilityText,
    string HolderName,
    string DueText)
{
    public static EquipmentRow From(EquipmentListItem item) => new(
        item.Id,
        item.InventoryNumber,
        item.Name,
        item.CategoryName,
        StateTextOf(item.ServiceState),
        item.IsAvailable ? "Свободно" : item.HolderName is null ? "Недоступно" : "Выдано",
        item.HolderName ?? "—",
        item.DueAtUtc is DateTime due ? due.ToLocalTime().ToString("dd.MM.yyyy HH:mm") : "—");

    public static string StateTextOf(EquipmentServiceState state) => state switch
    {
        EquipmentServiceState.Operational => "Исправно",
        EquipmentServiceState.Maintenance => "На обслуживании",
        EquipmentServiceState.Retired => "Списано",
        _ => state.ToString()
    };
}

/// <summary>Строка таблицы выдач с готовыми подписями и местным временем.</summary>
public sealed record LoanRow(
    int Id,
    string InventoryNumber,
    string EquipmentName,
    string BorrowerName,
    string IssuedText,
    string DueText,
    string ReturnedText,
    string StatusText)
{
    public static LoanRow From(EquipmentLoan loan) => new(
        loan.Id,
        loan.EquipmentItem.InventoryNumber,
        loan.EquipmentItem.Name,
        loan.Borrower.FullName,
        loan.IssuedAtUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm"),
        loan.DueAtUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm"),
        loan.ReturnedAtUtc?.ToLocalTime().ToString("dd.MM.yyyy HH:mm") ?? "—",
        loan.ReturnedAtUtc is null
            ? loan.IsOverdue ? "Просрочена" : "Открыта"
            : "Закрыта");
}

/// <summary>Строка истории событий выдачи.</summary>
public sealed record EventRow(string TypeText, string OccurredText, string Details)
{
    public static EventRow From(LoanEvent item)
    {
        var typeText = item.EventType switch
        {
            LoanEventType.Issued => "Выдача",
            LoanEventType.DueDateChanged => "Продление",
            LoanEventType.Returned => "Возврат",
            _ => item.EventType.ToString()
        };

        var details = item.EventType == LoanEventType.DueDateChanged
            ? $"{item.OldDueAtUtc?.ToLocalTime():dd.MM.yyyy HH:mm} -> {item.NewDueAtUtc?.ToLocalTime():dd.MM.yyyy HH:mm}"
            : item.Comment ?? string.Empty;

        return new EventRow(
            typeText,
            item.OccurredAtUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm"),
            details);
    }
}
