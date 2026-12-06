using Core;
using Core.Abstractions;
using Core.Domain;
using Core.Dto;
using Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

public sealed class EfOrderStore(AppDbContext db) : IOrderStore
{
    private static Order ToDomain(OrderRow row)
    {
        var lines = row.Lines
            .OrderBy(x => x.Position)
            .Select(x => new OrderLineDto(
                x.ProductId,
                x.Name,
                x.Price,
                x.Quantity))
            .ToList();

        var dto = new OrderDto(
            row.Id,
            row.CustomerId,
            lines,
            row.Status)
        {
            CreatedAt = row.CreatedAt
        };

        return Order.FromDto(dto);
    }

    private static List<OrderLineRow> ToRows(Order order)
    {
        return order.Lines
            .Select((line, index) => new OrderLineRow
            {
                OrderId = order.Id,
                ProductId = line.ProductId,
                Name = line.Name,
                Price = line.Price,
                Quantity = line.Quantity,
                Position = index
            })
            .ToList();
    }

    private static OrderRow ToRow(Order order) => new()
    {
        Id = order.Id,
        CustomerId = order.CustomerId,
        CreatedAt = order.CreatedAt,
        Status = order.Status,
        Lines = ToRows(order)
    };

    public IReadOnlyList<Order> List()
    {
        return db.Orders
            .AsNoTracking()
            .Include(x => x.Lines)
            .OrderBy(x => x.Id)
            .AsEnumerable()
            .Select(ToDomain)
            .ToList();
    }

    public Order? GetById(string id)
    {
        var row = db.Orders
            .AsNoTracking()
            .Include(x => x.Lines)
            .SingleOrDefault(x => x.Id == id);

        return row is null ? null : ToDomain(row);
    }

    public void Add(Order order)
    {
        db.Orders.Add(ToRow(order));

        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqliteException
            {
                SqliteExtendedErrorCode: 1555 or 2067
            })
        {
            throw new DomainException(
                $"Замовлення {order.Id} вже існує.", ex);
        }
    }

    public void Update(Order order)
    {
        var row = db.Orders
            .Include(x => x.Lines)
            .SingleOrDefault(x => x.Id == order.Id);

        if (row is null)
        {
            Add(order);
            return;
        }

        row.CustomerId = order.CustomerId;
        row.CreatedAt = order.CreatedAt;
        row.Status = order.Status;

        db.OrderLines.RemoveRange(row.Lines);
        row.Lines.Clear();
        row.Lines.AddRange(ToRows(order));

        db.SaveChanges();
    }

    public bool Remove(string id)
    {
        var row = db.Orders
            .SingleOrDefault(x => x.Id == id);

        if (row is null)
            return false;

        db.Orders.Remove(row);
        db.SaveChanges();

        return true;
    }

    public Task AddAsync(
        Order order,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        using var transaction = db.Database.BeginTransaction();

        OrderRules.CheckOrderLimit(order.CustomerId, List());

        Add(order);

        transaction.Commit();

        return Task.CompletedTask;
    }

    public Task<bool> TryUpdateAsync(
        Order order,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        using var transaction = db.Database.BeginTransaction();

        var existing = GetById(order.Id);

        if (existing is null)
            return Task.FromResult(false);

        OrderRules.CheckReplacement(existing, order, List());

        Update(order);

        transaction.Commit();

        return Task.FromResult(true);
    }
}
