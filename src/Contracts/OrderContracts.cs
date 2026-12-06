namespace Contracts;

public sealed record OrderLineDto(string ProductId, string Name, decimal Price, int Quantity);

public sealed record OrderDto(string Id, string CustomerId, DateTimeOffset? CreatedAt, IReadOnlyList<OrderLineDto> Lines, string Status, decimal Total);

public sealed record OrderPage(IReadOnlyList<OrderDto> Items, int Total);

public sealed record OrderTotalDto(string Id, decimal Total);

public sealed record SaveOrderRequest(string? CustomerId, List<SaveOrderLineRequest>? Lines);

public sealed record SaveOrderLineRequest(string? ProductId, string? Name, decimal? Price, int? Quantity);
