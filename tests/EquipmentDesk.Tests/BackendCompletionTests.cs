using EquipmentDesk.Core.Data;
using EquipmentDesk.Core.Models;
using EquipmentDesk.Core.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EquipmentDesk.Tests;

public class BackendCompletionTests : IAsyncLifetime
{
    private string _dbPath = string.Empty;
    private AppDbContext _db = null!;
    private EquipmentService _equipment = null!;
    private LoanService _loans = null!;
    private CategoryService _categories = null!;
    private BorrowerService _borrowers = null!;

    public async Task InitializeAsync()
    {
        _dbPath = Path.Combine(
            Path.GetTempPath(),
            "EquipmentDesk.Tests",
            $"{Guid.NewGuid():N}.db");

        Directory.CreateDirectory(Path.GetDirectoryName(_dbPath)!);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={_dbPath};Pooling=False")
            .Options;

        _db = new AppDbContext(options);
        await _db.Database.MigrateAsync();

        _equipment = new EquipmentService(_db);
        _loans = new LoanService(_db);
        _categories = new CategoryService(_db);
        _borrowers = new BorrowerService(_db);
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();

        DeleteIfExists(_dbPath);
        DeleteIfExists(_dbPath + "-wal");
        DeleteIfExists(_dbPath + "-shm");
    }

    private static void DeleteIfExists(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;

        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
    }

    private async Task<Category> AddCategoryAsync(string name)
    {
        var category = new Category();
        category.Rename(name);

        _db.Categories.Add(category);
        await _db.SaveChangesAsync();

        return category;
    }

    private async Task<Borrower> AddBorrowerAsync(string fullName)
    {
        var borrower = new Borrower
        {
            FullName = fullName,
            GroupOrDepartment = "ИС-21",
            Contact = "test@example.com"
        };

        _db.Borrowers.Add(borrower);
        await _db.SaveChangesAsync();

        return borrower;
    }

    private async Task<EquipmentItem> AddItemAsync(
        Category category,
        string inventoryNumber,
        string name,
        EquipmentServiceState state = EquipmentServiceState.Operational)
    {
        var item = new EquipmentItem
        {
            CategoryId = category.Id,
            InventoryNumber = inventoryNumber,
            Name = name,
            StorageLocation = "Каб. 101",
            ServiceState = state
        };

        _db.EquipmentItems.Add(item);
        await _db.SaveChangesAsync();

        return item;
    }

    private async Task<EquipmentLoan> AddLoanAsync(
        EquipmentItem item,
        Borrower borrower,
        DateTime issuedAtUtc,
        DateTime dueAtUtc,
        DateTime? returnedAtUtc = null)
    {
        var loan = new EquipmentLoan
        {
            EquipmentItemId = item.Id,
            BorrowerId = borrower.Id,
            IssuedAtUtc = issuedAtUtc,
            DueAtUtc = dueAtUtc,
            ReturnedAtUtc = returnedAtUtc
        };

        _db.Loans.Add(loan);
        await _db.SaveChangesAsync();

        return loan;
    }

    private async Task SeedSearchDataAsync()
    {
        var category = await AddCategoryAsync("Проекторы");
        var other = await AddCategoryAsync("Ноутбуки");

        var ivanov = await AddBorrowerAsync("Иванов Иван Иванович");
        await AddBorrowerAsync("Петрова Анна Сергеевна");

        var overdue = await AddItemAsync(category, "PRJ-001", "Проектор Epson");
        await AddItemAsync(category, "PRJ-002", "Проектор BenQ");
        await AddItemAsync(other, "NB-001", "Ноутбук Lenovo", EquipmentServiceState.Maintenance);

        var now = DateTime.UtcNow;
        await AddLoanAsync(overdue, ivanov, now.AddDays(-5), now.AddDays(-1));
    }

    [Fact]
    public async Task SearchAsync_FindsCyrillicCaseInsensitive()
    {
        await SeedSearchDataAsync();

        var byName = await _equipment.SearchAsync(new EquipmentFilter(SearchText: "проектор"));
        Assert.Equal(2, byName.Count);

        var byHolder = await _equipment.SearchAsync(new EquipmentFilter(SearchText: "ИВАНОВ"));
        var single = Assert.Single(byHolder);
        Assert.Equal("PRJ-001", single.InventoryNumber);
        Assert.True(single.IsOverdue);

        var empty = await _equipment.SearchAsync(new EquipmentFilter(SearchText: "принтер"));
        Assert.Empty(empty);
    }

    [Fact]
    public async Task SearchAsync_FiltersByAvailability()
    {
        await SeedSearchDataAsync();

        var available = await _equipment.SearchAsync(
            new EquipmentFilter(Availability: EquipmentAvailabilityFilter.Available));
        var free = Assert.Single(available);
        Assert.Equal("PRJ-002", free.InventoryNumber);

        var issued = await _equipment.SearchAsync(
            new EquipmentFilter(Availability: EquipmentAvailabilityFilter.Issued));
        Assert.Equal("PRJ-001", Assert.Single(issued).InventoryNumber);

        var overdue = await _equipment.SearchAsync(
            new EquipmentFilter(Availability: EquipmentAvailabilityFilter.Overdue));
        Assert.Equal("PRJ-001", Assert.Single(overdue).InventoryNumber);

        var maintenance = await _equipment.SearchAsync(
            new EquipmentFilter(Availability: EquipmentAvailabilityFilter.Maintenance));
        Assert.Equal("NB-001", Assert.Single(maintenance).InventoryNumber);
    }

    [Fact]
    public async Task SearchAsync_CombinesCategoryAndText()
    {
        await SeedSearchDataAsync();

        var categories = await _categories.GetAllAsync();
        var projectors = categories.Single(c => c.Name == "Проекторы");

        var rows = await _equipment.SearchAsync(new EquipmentFilter(
            SearchText: "benq",
            CategoryId: projectors.Id));

        Assert.Equal("PRJ-002", Assert.Single(rows).InventoryNumber);
    }

    [Fact]
    public async Task LoansSearch_FiltersByStateAndBorrower()
    {
        await SeedSearchDataAsync();

        var open = await _loans.SearchAsync(new LoanFilter(State: LoanStateFilter.Open));
        Assert.Single(open);

        var closed = await _loans.SearchAsync(new LoanFilter(State: LoanStateFilter.Closed));
        Assert.Empty(closed);

        var overdue = await _loans.SearchAsync(new LoanFilter(State: LoanStateFilter.Overdue));
        Assert.Single(overdue);

        var byBorrower = await _loans.SearchAsync(new LoanFilter(SearchText: "иванов"));
        Assert.Single(byBorrower);
    }

    [Fact]
    public async Task DeleteAsync_ProtectsUsedRecords()
    {
        await SeedSearchDataAsync();

        var categories = await _categories.GetAllAsync();
        var projectors = categories.Single(c => c.Name == "Проекторы");

        var categoryResult = await _categories.DeleteAsync(projectors.Id);
        Assert.False(categoryResult.Success);

        var borrowers = await _borrowers.GetAllAsync();
        var ivanov = borrowers.Single(b => b.FullName.StartsWith("Иванов"));

        var borrowerResult = await _borrowers.DeleteAsync(ivanov.Id);
        Assert.False(borrowerResult.Success);

        var loans = await _loans.SearchAsync(new LoanFilter());
        var issuedItemId = loans.Single().EquipmentItemId;

        var itemResult = await _equipment.DeleteAsync(issuedItemId);
        Assert.False(itemResult.Success);
    }

    [Fact]
    public async Task DeleteAsync_RemovesUnusedRecords()
    {
        var category = await AddCategoryAsync("Пустая");
        var borrower = await AddBorrowerAsync("Сидоров Сидор");
        var item = await AddItemAsync(category, "FREE-01", "Свободный проектор");

        Assert.True((await _equipment.DeleteAsync(item.Id)).Success);
        Assert.True((await _categories.DeleteAsync(category.Id)).Success);
        Assert.True((await _borrowers.DeleteAsync(borrower.Id)).Success);

        Assert.Empty(await _equipment.GetAllAsync());
        Assert.Empty(await _categories.GetAllAsync());
        Assert.Empty(await _borrowers.GetAllAsync());
    }

    [Fact]
    public async Task DemoDataSeeder_IsIdempotent()
    {
        await DemoDataSeeder.SeedAsync(_db);

        var categories = await _db.Categories.CountAsync();
        var items = await _db.EquipmentItems.CountAsync();
        var loans = await _db.Loans.CountAsync();
        var events = await _db.LoanEvents.CountAsync();

        Assert.Equal(3, categories);
        Assert.Equal(4, items);
        Assert.Equal(2, loans);
        Assert.Equal(3, events);

        await DemoDataSeeder.SeedAsync(_db);

        Assert.Equal(categories, await _db.Categories.CountAsync());
        Assert.Equal(items, await _db.EquipmentItems.CountAsync());
        Assert.Equal(loans, await _db.Loans.CountAsync());
        Assert.Equal(events, await _db.LoanEvents.CountAsync());
    }

    [Fact]
    public async Task Model_RejectsDueBeforeIssued()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            "EquipmentDesk.Tests",
            $"{Guid.NewGuid():N}.db");

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={path};Pooling=False")
            .Options;

        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var category = new Category();
        category.Rename("Тест");
        db.Categories.Add(category);
        await db.SaveChangesAsync();

        var item = new EquipmentItem
        {
            CategoryId = category.Id,
            InventoryNumber = "T-01",
            Name = "Тест",
            StorageLocation = "Каб. 1"
        };
        db.EquipmentItems.Add(item);

        var borrower = new Borrower
        {
            FullName = "Тест",
            GroupOrDepartment = "Тест",
            Contact = "test@example.com"
        };
        db.Borrowers.Add(borrower);
        await db.SaveChangesAsync();

        db.Loans.Add(new EquipmentLoan
        {
            EquipmentItemId = item.Id,
            BorrowerId = borrower.Id,
            IssuedAtUtc = DateTime.UtcNow,
            DueAtUtc = DateTime.UtcNow.AddDays(-1)
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        DeleteIfExists(path);
    }
}
