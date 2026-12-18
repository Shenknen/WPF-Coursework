using EquipmentDesk.Core.Data;
using EquipmentDesk.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace EquipmentDesk.Core.Services;

public class EquipmentService
{
    private readonly AppDbContext _db;

    public EquipmentService(AppDbContext db) { _db = db; }

    public async Task<(bool Success, string? Error)> AddAsync(EquipmentItem item)
    {//блок валидации

        item.Name = item.Name?.Trim() ?? string.Empty;
        item.InventoryNumber = EquipmentItem.NormalizeInventoryNumber(item.InventoryNumber ?? string.Empty);
        item.StorageLocation = item.StorageLocation?.Trim() ?? string.Empty;
        

        item.SerialNumber = string.IsNullOrWhiteSpace(item.SerialNumber) 
            ? null 
            : item.SerialNumber.Trim();

        if (string.IsNullOrWhiteSpace(item.Name))
            return(false, "Название оборудования не может быть пустым");

        if (string.IsNullOrWhiteSpace(item.InventoryNumber))
            return(false, "Инвентарный номер не может быть пустым");

        if (string.IsNullOrWhiteSpace(item.StorageLocation))
            return(false, "Место хранения не может быть пустым");

        var categoryExists = await _db.Categories.AnyAsync(c => c.Id == item.CategoryId);
        if (!categoryExists)
            return (false, "Выбранная категория не найдена");
        
        var duplicate = await _db.EquipmentItems
            .AnyAsync(e => e.InventoryNumber == item.InventoryNumber);

        if(duplicate)
            return(false, $"Оборудование с номером '{item.InventoryNumber}' уже существует");
        
        item.ServiceState = EquipmentServiceState.Operational;

        try
        {
            _db.EquipmentItems.Add(item);
            await _db.SaveChangesAsync();
            return(true, null);
        }
        catch (DbUpdateException)
        {
            _db.Entry(item).State = EntityState.Detached;
            return(false, $"Оборудование с номером '{item.InventoryNumber}' уже существует");
        }
    }

    public async Task<(bool Success, string? Error)> UpdateAsync(int id, int categoryId, string inventoryNumber, string name, string? serialNumber, string storageLocation)
    {
        inventoryNumber = EquipmentItem.NormalizeInventoryNumber(inventoryNumber ?? string.Empty);
        name = name?.Trim()  ?? string.Empty;
        storageLocation = storageLocation?.Trim() ?? string.Empty;
        serialNumber = string.IsNullOrWhiteSpace(serialNumber)
            ? null 
            : serialNumber.Trim();
        
        if (string.IsNullOrWhiteSpace(name))
            return(false, "Название оборудования не может быть пустым");
        
        if (string.IsNullOrWhiteSpace(inventoryNumber))
            return(false, "Инвентарный номер не может быть пустым");

        if (string.IsNullOrWhiteSpace(storageLocation))
            return(false, "Место хранения не может быть пустым");

        var categoryExists = await _db.Categories.AnyAsync(c => c.Id == categoryId);
        if (!categoryExists)
            return(false, "Выбранная категория не найдена");

        var item = await _db.EquipmentItems.FindAsync(id);
        if (item == null)
            return(false, "Оборудование не найдено");
        
        var duplicate = await _db.EquipmentItems
            .AnyAsync(e => e.Id != id && e.InventoryNumber == inventoryNumber);

        if(duplicate)
            return(false, $"Оборудование с номером '{inventoryNumber}' уже существует");
        
        item.CategoryId = categoryId;
        item.InventoryNumber = inventoryNumber;
        item.Name = name;
        item.SerialNumber = serialNumber;
        item.StorageLocation = storageLocation;

        try
        {
            await _db.SaveChangesAsync();
            return(true, null);
        }
        catch(DbUpdateException)
        {
            _db.ChangeTracker.Clear();
            return(false, $"Оборудование с номером '{inventoryNumber}' уже существует");
        }
    }

    public async Task<(bool Success, string? Error)> ChangeStateAsync(int id, EquipmentServiceState newState)
    {
        if (!Enum.IsDefined(newState))
            return(false, "Неизвестное состояние оборудования");
        
        var item = await _db.EquipmentItems.FindAsync(id);
        if (item == null)
            return(false, "Оборудование не найдено");
            
        if(item.ServiceState == newState)
            return(true, null);
        
        if (item.ServiceState == EquipmentServiceState.Retired)
            return(false, "Списанное оборудование нельзя изменить");
        
        var hasOpenLoan = await _db.Loans.AnyAsync(
            l => l.EquipmentItemId == id && l.ReturnedAtUtc == null);
        
        if (hasOpenLoan)
            return(false, "Нельзя изменить состояние выбранного оборудования. Сначала оформите возврат");

        item.ServiceState = newState;

        try
        {
            await _db.SaveChangesAsync();
            return(true, null);
        }
        catch (DbUpdateException)
        {
            _db.ChangeTracker.Clear();
            return(false, "Не удалось сохранить изменения оборудования");
        }            
    }

    public async Task<List<EquipmentItem>> GetAllAsync()
    {
        return await _db.EquipmentItems
            .AsNoTracking()
            .Include(e => e.Category)
            .OrderBy(e => e.InventoryNumber)
            .ThenBy(e => e.Id)
            .ToListAsync();
    }

    public async Task<EquipmentItem?> GetByIdAsync(int id)
    {
        return await _db.EquipmentItems
            .AsNoTracking()
            .Include(e => e.Category)
            .FirstOrDefaultAsync(e => e.Id == id);
    }

    /// <summary>
    /// Список для таблицы оборудования: поиск, фильтр категории и доступности.
    /// Поиск по тексту выполняется в памяти, потому что SQLite не умеет
    /// регистронезависимый LIKE для кириллицы.
    /// </summary>
    public async Task<List<EquipmentListItem>> SearchAsync(EquipmentFilter filter)
    {
        var now = DateTime.UtcNow;

        IQueryable<EquipmentItem> query = _db.EquipmentItems.AsNoTracking();

        if (filter.CategoryId is int categoryId)
            query = query.Where(e => e.CategoryId == categoryId);

        query = filter.Availability switch
        {
            EquipmentAvailabilityFilter.Available => query.Where(e =>
                e.ServiceState == EquipmentServiceState.Operational &&
                !_db.Loans.Any(l => l.EquipmentItemId == e.Id && l.ReturnedAtUtc == null)),

            EquipmentAvailabilityFilter.Issued => query.Where(e =>
                _db.Loans.Any(l => l.EquipmentItemId == e.Id && l.ReturnedAtUtc == null)),

            EquipmentAvailabilityFilter.Overdue => query.Where(e =>
                _db.Loans.Any(l => l.EquipmentItemId == e.Id &&
                                   l.ReturnedAtUtc == null &&
                                   l.DueAtUtc < now)),

            EquipmentAvailabilityFilter.Maintenance => query.Where(e =>
                e.ServiceState == EquipmentServiceState.Maintenance),

            EquipmentAvailabilityFilter.Retired => query.Where(e =>
                e.ServiceState == EquipmentServiceState.Retired),

            _ => query
        };

        var items = await query
            .Include(e => e.Category)
            .OrderBy(e => e.InventoryNumber)
            .ThenBy(e => e.Id)
            .ToListAsync();

        var ids = items.Select(i => i.Id).ToList();

        var openLoans = ids.Count == 0
            ? new List<EquipmentLoan>()
            : await _db.Loans
                .AsNoTracking()
                .Where(l => l.ReturnedAtUtc == null && ids.Contains(l.EquipmentItemId))
                .Include(l => l.Borrower)
                .ToListAsync();

        var loanByItem = openLoans.ToDictionary(l => l.EquipmentItemId);

        var rows = items.Select(e =>
        {
            loanByItem.TryGetValue(e.Id, out var loan);

            var isAvailable = e.ServiceState == EquipmentServiceState.Operational
                              && loan is null;

            return new EquipmentListItem(
                e.Id,
                e.InventoryNumber,
                e.Name,
                e.Category.Name,
                e.ServiceState,
                isAvailable,
                loan?.Borrower.FullName,
                loan?.DueAtUtc,
                loan is not null && loan.DueAtUtc < now);
        }).ToList();

        var text = filter.SearchText?.Trim();

        if (!string.IsNullOrEmpty(text))
        {
            rows = rows
                .Where(r =>
                    r.InventoryNumber.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                    r.Name.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                    (r.HolderName?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false))
                .ToList();
        }

        return rows;
    }

    public async Task<(bool Success, string? Error)> DeleteAsync(int id)
    {
        var item = await _db.EquipmentItems.FindAsync(id);

        if (item == null)
            return (false, "Оборудование не найдено");

        var wasIssued = await _db.Loans.AnyAsync(l => l.EquipmentItemId == id);

        if (wasIssued)
            return (false, "Оборудование участвовало в выдачах. Его можно только списать");

        try
        {
            _db.EquipmentItems.Remove(item);
            await _db.SaveChangesAsync();
            return (true, null);
        }
        catch (DbUpdateException)
        {
            _db.ChangeTracker.Clear();
            return (false, "Не удалось удалить оборудование");
        }
    }
}