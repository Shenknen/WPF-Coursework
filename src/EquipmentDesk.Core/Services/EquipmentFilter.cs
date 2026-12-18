using EquipmentDesk.Core.Models;

namespace EquipmentDesk.Core.Services;

public enum EquipmentAvailabilityFilter
{
    All,
    Available,
    Issued,
    Overdue,
    Maintenance,
    Retired
}

public sealed record EquipmentFilter(
    string? SearchText = null,
    int? CategoryId = null,
    EquipmentAvailabilityFilter Availability = EquipmentAvailabilityFilter.All);

public sealed record EquipmentListItem(
    int Id,
    string InventoryNumber,
    string Name,
    string CategoryName,
    EquipmentServiceState ServiceState,
    bool IsAvailable,
    string? HolderName,
    DateTime? DueAtUtc,
    bool IsOverdue);
