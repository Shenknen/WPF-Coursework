using EquipmentDesk.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace EquipmentDesk.Core.Data;

/// <summary>
/// Однократное заполнение учебной БД. Если категории уже есть,
/// повторный запуск ничего не добавляет.
/// </summary>
public static class DemoDataSeeder
{
    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        if (await db.Categories.AnyAsync(ct))
            return;

        var laptops = new Category();
        laptops.Rename("Ноутбуки");

        var projectors = new Category();
        projectors.Rename("Проекторы");

        var tablets = new Category();
        tablets.Rename("Планшеты");

        db.Categories.AddRange(laptops, projectors, tablets);
        await db.SaveChangesAsync(ct);

        var ivanov = new Borrower
        {
            FullName = "Иванов Иван Иванович",
            GroupOrDepartment = "ИС-21",
            Contact = "ivanov@example.com"
        };

        var petrova = new Borrower
        {
            FullName = "Петрова Анна Сергеевна",
            GroupOrDepartment = "Кафедра ИТ",
            Contact = "petrova@example.com"
        };

        db.Borrowers.AddRange(ivanov, petrova);
        await db.SaveChangesAsync(ct);

        var nb1 = new EquipmentItem
        {
            CategoryId = laptops.Id,
            InventoryNumber = "NB-001",
            Name = "Ноутбук Lenovo ThinkPad",
            SerialNumber = "SN-NB-001",
            StorageLocation = "Каб. 101"
        };

        var nb2 = new EquipmentItem
        {
            CategoryId = laptops.Id,
            InventoryNumber = "NB-002",
            Name = "Ноутбук HP ProBook",
            StorageLocation = "Каб. 101"
        };

        var prj1 = new EquipmentItem
        {
            CategoryId = projectors.Id,
            InventoryNumber = "PRJ-001",
            Name = "Проектор Epson",
            StorageLocation = "Каб. 102"
        };

        var tab1 = new EquipmentItem
        {
            CategoryId = tablets.Id,
            InventoryNumber = "TAB-001",
            Name = "Планшет Samsung",
            StorageLocation = "Каб. 103",
            ServiceState = EquipmentServiceState.Maintenance
        };

        db.EquipmentItems.AddRange(nb1, nb2, prj1, tab1);
        await db.SaveChangesAsync(ct);

        var now = DateTime.UtcNow;

        // Открытая выдача: ноутбук выдан, срок ещё не прошёл.
        var openLoan = new EquipmentLoan
        {
            EquipmentItemId = nb1.Id,
            BorrowerId = ivanov.Id,
            IssuedAtUtc = now.AddDays(-1),
            DueAtUtc = now.AddDays(3),
            IssueComment = "Для защиты лабораторной"
        };

        db.Loans.Add(openLoan);
        db.LoanEvents.Add(new LoanEvent
        {
            Loan = openLoan,
            EventType = LoanEventType.Issued,
            OccurredAtUtc = now.AddDays(-1),
            Comment = "Для защиты лабораторной"
        });

        // Закрытая выдача: проектор вернули вовремя.
        var closedLoan = new EquipmentLoan
        {
            EquipmentItemId = prj1.Id,
            BorrowerId = petrova.Id,
            IssuedAtUtc = now.AddDays(-10),
            DueAtUtc = now.AddDays(-5),
            ReturnedAtUtc = now.AddDays(-6),
            ReturnCondition = "Исправен",
            ReturnComment = "Без замечаний"
        };

        db.Loans.Add(closedLoan);
        db.LoanEvents.Add(new LoanEvent
        {
            Loan = closedLoan,
            EventType = LoanEventType.Issued,
            OccurredAtUtc = now.AddDays(-10)
        });
        db.LoanEvents.Add(new LoanEvent
        {
            Loan = closedLoan,
            EventType = LoanEventType.Returned,
            OccurredAtUtc = now.AddDays(-6),
            Comment = "Без замечаний"
        });

        await db.SaveChangesAsync(ct);
    }
}
