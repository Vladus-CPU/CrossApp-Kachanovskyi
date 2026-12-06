using Api.Validation;
using Contracts;
using Core.Abstractions;
using Core.Domain;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Api.Endpoints;

public static class OrderEndpoints
{
    public static void MapOrders(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/orders").WithTags("Orders");

        group.MapGet("/", GetAll);
        group.MapGet("/{id}", GetById).ProducesProblem(404);
        group.MapPost("/", Create).AddEndpointFilter<OrderValidationFilter>().ProducesValidationProblem().ProducesProblem(409);
        group.MapPut("/{id}", Update).AddEndpointFilter<OrderValidationFilter>().ProducesValidationProblem().ProducesProblem(404).ProducesProblem(409);
        group.MapDelete("/{id}", Delete).ProducesProblem(404);
        group.MapGet("/{id}/total", GetTotal).ProducesProblem(404);
    }

    private static OrderDto ToDto(Order order)
    {
        var lines = order.Lines.Select(line => new OrderLineDto(line.ProductId, line.Name, line.Price, line.Quantity)).ToList();

        return new OrderDto(order.Id, order.CustomerId, order.CreatedAt, lines, order.Status.ToString(), order.Total);
    }

    private static ProblemHttpResult OrderNotFound(string id)
    {
        return TypedResults.Problem(statusCode: 404, title: "Замовлення не знайдено", detail: $"Замовлення з ID {id} не існує.");
    }

    private static async Task<Results<Ok<OrderPage>, ValidationProblem>> GetAll(IOrderStore store, CancellationToken ct, int page = 1, int pageSize = 20, string? search = null, string sort = "id", bool desc = false)
    {
        var errors = new Dictionary<string, string[]>();

        if (page < 1)
            errors["page"] = ["Номер сторінки має бути більшим за нуль."];

        if (pageSize < 1 || pageSize > 100)
            errors["pageSize"] = ["Розмір сторінки має бути від 1 до 100."];

        if (sort is not ("id" or "customer" or "date" or "total"))
            errors["sort"] = ["Невідомий параметр сортування."];

        if (errors.Count > 0)
            return TypedResults.ValidationProblem(errors);

        var orders = await store.ListAsync(ct);
        var query = orders.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(order => order.Id.Contains(search, StringComparison.OrdinalIgnoreCase) || order.CustomerId.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        IOrderedEnumerable<Order> sorted = (sort, desc) switch
        {
            ("customer", false) => query.OrderBy(x => x.CustomerId),
            ("customer", true) => query.OrderByDescending(x => x.CustomerId),
            ("date", false) => query.OrderBy(x => x.CreatedAt),
            ("date", true) => query.OrderByDescending(x => x.CreatedAt),
            ("total", false) => query.OrderBy(x => x.Total),
            ("total", true) => query.OrderByDescending(x => x.Total),
            ("id", true) => query.OrderByDescending(x => x.Id),
            _ => query.OrderBy(x => x.Id)
        };

        var filtered = sorted.ThenBy(x => x.Id).ToList();

        int total = filtered.Count;
        long skip = (long)(page - 1) * pageSize;

        var items = skip >= total ? new List<OrderDto>() : filtered.Skip((int)skip).Take(pageSize).Select(ToDto).ToList();

        return TypedResults.Ok(new OrderPage(items, total));
    }

    private static async Task<Results<Ok<OrderDto>, ProblemHttpResult>> GetById(string id, IOrderStore store, CancellationToken ct)
    {
        var order = await store.GetByIdAsync(id, ct);

        if (order is null)
            return OrderNotFound(id);

        return TypedResults.Ok(ToDto(order));
    }

    private static async Task<Created<OrderDto>> Create(SaveOrderRequest request, IOrderStore store, CancellationToken ct)
    {
        var order = Order.Create(request.CustomerId!);

        foreach (var line in request.Lines!)
        {
            order.AddLine(line.ProductId!, line.Name!, line.Price!.Value, line.Quantity!.Value);
        }

        await store.AddAsync(order, ct);

        return TypedResults.Created($"/api/v1/orders/{order.Id}", ToDto(order));
    }

    private static async Task<Results<Ok<OrderDto>, ProblemHttpResult>> Update(string id, SaveOrderRequest request, IOrderStore store, CancellationToken ct)
    {
        var existing = await store.GetByIdAsync(id, ct);

        if (existing is null)
            return OrderNotFound(id);

        var lines = request.Lines!.Select(line => new Core.Dto.OrderLineDto(line.ProductId!, line.Name!, line.Price!.Value, line.Quantity!.Value)).ToList();

        var dto = new Core.Dto.OrderDto(existing.Id, request.CustomerId!, lines, OrderStatus.Draft)
        {
            CreatedAt = existing.CreatedAt
        };

        var replacement = Order.FromDto(dto);

        if (!await store.TryUpdateAsync(replacement, ct))
            return OrderNotFound(id);

        return TypedResults.Ok(ToDto(replacement));
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Delete(string id, IOrderStore store, CancellationToken ct)
    {
        if (!await store.RemoveAsync(id, ct))
            return OrderNotFound(id);

        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<OrderTotalDto>, ProblemHttpResult>> GetTotal(string id, IOrderStore store, CancellationToken ct)
    {
        var order = await store.GetByIdAsync(id, ct);

        if (order is null)
            return OrderNotFound(id);

        return TypedResults.Ok(new OrderTotalDto(order.Id, order.Total));
    }
}
