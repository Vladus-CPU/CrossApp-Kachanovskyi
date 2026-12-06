using System.ComponentModel.DataAnnotations;
using global::Contracts;

namespace Web.Contracts;

public sealed class OrderModel
{
    public string Id { get; set; } = "";

    [Required(ErrorMessage = "Вкажіть ідентифікатор клієнта.")]
    [StringLength(100, ErrorMessage = "Максимум 100 символів.")]
    public string CustomerId { get; set; } = "";

    [MinLength(1, ErrorMessage = "Додайте хоча б одну позицію.")]
    public List<OrderLineModel> Lines { get; set; } = [new OrderLineModel()];

    public SaveOrderRequest ToRequest()
    {
        var lines = Lines.Select(line => new SaveOrderLineRequest(line.ProductId, line.Name, line.Price, line.Quantity)).ToList();

        return new SaveOrderRequest(CustomerId, lines);
    }

    public static OrderModel FromDto(OrderDto dto)
    {
        return new OrderModel
        {
            Id = dto.Id,
            CustomerId = dto.CustomerId,
            Lines = dto.Lines.Select(line => new OrderLineModel
            {
                ProductId = line.ProductId,
                Name = line.Name,
                Price = line.Price,
                Quantity = line.Quantity
            }).ToList()
        };
    }
}

public sealed class OrderLineModel
{
    [Required(ErrorMessage = "Вкажіть ID товару.")]
    [StringLength(100, ErrorMessage = "Максимум 100 символів.")]
    public string ProductId { get; set; } = "";

    [Required(ErrorMessage = "Вкажіть назву товару.")]
    [StringLength(200, ErrorMessage = "Максимум 200 символів.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Вкажіть ціну.")]
    [Range(typeof(decimal), "0", "99999999999999999999", ErrorMessage = "Ціна не може бути від'ємною.")]
    public decimal? Price { get; set; }

    [Required(ErrorMessage = "Вкажіть кількість.")]
    [Range(1, int.MaxValue, ErrorMessage = "Кількість має бути більшою за нуль.")]
    public int? Quantity { get; set; } = 1;
}
