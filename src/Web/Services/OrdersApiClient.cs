using System.Net.Http.Json;
using System.Text.Json;
using global::Contracts;
using Web.Contracts;

namespace Web.Services;

public sealed class OrdersApiClient(HttpClient http)
{
    public Task<ApiResult<OrderPage>> ListAsync(int page = 1, int pageSize = 20, string? search = null, string sort = "id", bool desc = false, CancellationToken ct = default)
    {
        var url = $"api/v1/orders?page={page}&pageSize={pageSize}&search={Uri.EscapeDataString(search ?? "")}&sort={sort}&desc={desc}";

        return GetAsync<OrderPage>(url, ct);
    }

    public Task<ApiResult<OrderDto>> FindAsync(string id, CancellationToken ct = default)
    {
        return GetAsync<OrderDto>($"api/v1/orders/{id}", ct);
    }

    public Task<ApiResult> CreateAsync(OrderModel model, CancellationToken ct = default)
    {
        return SendAsync(HttpMethod.Post, "api/v1/orders", model.ToRequest(), ct);
    }

    public Task<ApiResult> UpdateAsync(OrderModel model, CancellationToken ct = default)
    {
        return SendAsync(HttpMethod.Put, $"api/v1/orders/{model.Id}", model.ToRequest(), ct);
    }

    public Task<ApiResult> DeleteAsync(string id, CancellationToken ct = default)
    {
        return SendAsync(HttpMethod.Delete, $"api/v1/orders/{id}", null, ct);
    }

    private async Task<ApiResult<T>> GetAsync<T>(string url, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(url, ct);

            if (!response.IsSuccessStatusCode)
            {
                var error = await ReadErrorAsync(response, ct);

                return new ApiResult<T>(false, Message: error.Message, StatusCode: error.StatusCode);
            }

            var data = await response.Content.ReadFromJsonAsync<T>(cancellationToken: ct);

            if (data is null)
                return new ApiResult<T>(false, Message: "Api повернув порожню відповідь.");

            return new ApiResult<T>(true, data);
        }
        catch (HttpRequestException)
        {
            return new ApiResult<T>(false, Message: "Api недоступний. Перевірте, чи запущено src/Api.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new ApiResult<T>(false, Message: "Перевищено час очікування відповіді.");
        }
        catch (JsonException)
        {
            return new ApiResult<T>(false, Message: "Некоректна відповідь Api.");
        }
    }

    private async Task<ApiResult> SendAsync(HttpMethod method, string url, SaveOrderRequest? model, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, url);

            if (model is not null)
                request.Content = JsonContent.Create(model);

            using var response = await http.SendAsync(request, ct);

            if (response.IsSuccessStatusCode)
                return new ApiResult(true);

            return await ReadErrorAsync(response, ct);
        }
        catch (HttpRequestException)
        {
            return new ApiResult(false, "Api недоступний. Перевірте, чи запущено src/Api.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new ApiResult(false, "Перевищено час очікування відповіді.");
        }
    }

    private static async Task<ApiResult> ReadErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        ProblemResponse? problem = null;

        try
        {
            problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(cancellationToken: ct);
        }
        catch (JsonException)
        {
            return new ApiResult(false, $"Помилка сервера: {(int)response.StatusCode}.", StatusCode: (int)response.StatusCode);
        }
        catch (NotSupportedException)
        {
            return new ApiResult(false, $"Помилка сервера: {(int)response.StatusCode}.", StatusCode: (int)response.StatusCode);
        }

        string message = problem?.Detail ?? problem?.Title ?? $"Помилка сервера: {(int)response.StatusCode}.";

        if (problem?.Errors is { Count: > 0 })
            message = string.Join(" ", problem.Errors.Values.SelectMany(errors => errors));

        return new ApiResult(false, message, problem?.Errors, (int)response.StatusCode);
    }
}