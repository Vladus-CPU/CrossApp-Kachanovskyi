
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Cli;
using Core;
using Core.Configuration;
using Core.Domain;
using Core.Dto;
using Core.Events;
using Core.Import;
using Core.Reports;
using Core.Services;
using Core.Storage;
using Microsoft.Extensions.Configuration;

Console.OutputEncoding = Encoding.UTF8;

string environment = Environment.GetEnvironmentVariable("CROSSAPP_ENVIRONMENT") ?? "Development";
string[] configArgs = args.Where(a => a.StartsWith("--", StringComparison.Ordinal) && a.Contains('=')).ToArray();

AppOptions options;
string storagePath;
string? apiKey;

try
{
    var builder = new ConfigurationBuilder()
        .SetBasePath(AppContext.BaseDirectory)
        .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
        .AddJsonFile($"appsettings.{environment}.json", optional: true)
        .AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true)
        .AddEnvironmentVariables(prefix: "CROSSAPP_");

    if (configArgs.Length > 0)
        builder.AddCommandLine(configArgs);

    var config = builder.Build();
    options = config.Get<AppOptions>() ?? new AppOptions();

    string? oldDataPath = Environment.GetEnvironmentVariable("CROSSAPP_DATA_PATH");

    var storage = new StorageOptions
    {
        DataPath = string.IsNullOrWhiteSpace(oldDataPath) ? options.Storage.DataPath : oldDataPath,
        FileName = options.Storage.FileName
    };

    storagePath = storage.ResolveFullPath(AppContext.BaseDirectory);
    apiKey = config["Integration:ApiKey"];
}
catch (Exception ex) when (ex is IOException or ArgumentException or InvalidOperationException)
{
    Console.WriteLine($"Помилка конфігурації: {ex.Message}");
    return 1;
}

if (args.Length > 0 &&
    (args[0].Equals("export", StringComparison.OrdinalIgnoreCase) ||
     args[0].Equals("import", StringComparison.OrdinalIgnoreCase)))
{
    Console.WriteLine($"Файл даних : {storagePath}");
    Console.WriteLine(string.IsNullOrEmpty(apiKey) ? "ApiKey: не заданий" : $"ApiKey: присутній, довжина {apiKey.Length}");
    Console.WriteLine($"Профіль: {environment}, лог: {options.Logging.MinimumLevel}, валюта: {options.Orders.Currency}");

    try
    {
        if (args[0].Equals("export", StringComparison.OrdinalIgnoreCase))
            return ExportOrders(storagePath);

        return await ImportOrdersFileAsync(args, storagePath);
    }
    catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException or DomainException)
    {
        Console.WriteLine($"Помилка: {ex.Message}");
        return 1;
    }
}

if (args.Length > 0 &&
    (args[0].Equals("import-orders", StringComparison.OrdinalIgnoreCase) ||
     args[0].Equals("import-stream", StringComparison.OrdinalIgnoreCase)))
{
    return await RunOrderImportAsync(args);
}

if (args.Length > 0 && args[0] == "generate-orders")
{
    string outputPath = Path.Combine("data", "large-orders.json");
    int count = 1000000;

    GenerateLargeOrders(outputPath, count);
    Console.WriteLine($"Створено {count} замовлень: {outputPath}");

    return 0;
}

string? reportCommand = args.FirstOrDefault(a => a.StartsWith("report-", StringComparison.OrdinalIgnoreCase));

if (reportCommand is not null)
{
    try
    {
        RunReports(reportCommand, args, storagePath);
        return 0;
    }
    catch (InvalidDataException ex)
    {
        Console.WriteLine($"Помилка: {ex.Message}");
        return 1;
    }
}

if (args.Length > 0 && args[0].Equals("--order", StringComparison.OrdinalIgnoreCase))
{
    Console.WriteLine("=== Успішний сценарій ===");

    Order order = Order.Create("C-001");
    order.AddLine("P-001", "Ноутбук", 28999.90m, 1);
    order.AddLine("P-002", "Миша", 649.50m, 2);

    Console.WriteLine(order);

    order.Confirm();
    Console.WriteLine(order);

    OrderDto dto = order.ToDto();
    Order restoredOrder = Order.FromDto(dto);

    Console.WriteLine($"Відновлено з DTO: {restoredOrder}");
    Console.WriteLine();

    Console.WriteLine("=== Порушення інваріантів ===");

    try
    {
        Order.Create("");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Порожній ID клієнта: {ex.Message}");
    }

    try
    {
        Order testOrder = Order.Create("C-002");
        testOrder.AddLine("P-003", "Клавіатура", 1299.00m, 0);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Неправильна кількість: {ex.Message}");
    }

    try
    {
        Order testOrder = Order.Create("C-003");
        testOrder.AddLine("P-004", "Монітор", -100m, 1);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Неправильна ціна: {ex.Message}");
    }

    try
    {
        Order emptyOrder = Order.Create("C-004");
        emptyOrder.Confirm();
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Порожнє замовлення: {ex.Message}");
    }

    try
    {
        order.AddLine("P-005", "Навушники", 2199.50m, 1);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Зміна підтвердженого замовлення: {ex.Message}");
    }

    try
    {
        order.Confirm();
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Повторне підтвердження: {ex.Message}");
    }

    Order cancelledOrder = Order.Create("C-005");
    cancelledOrder.AddLine("P-006", "SSD", 2999.99m, 1);
    cancelledOrder.Cancel();

    try
    {
        cancelledOrder.Confirm();
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Підтвердження скасованого: {ex.Message}");
    }

    Console.WriteLine();
    Console.WriteLine("=== ImportResult ===");

    var orderDtos = new List<OrderDto>
    {
        order.ToDto(),
        new OrderDto("O-002", "", [], OrderStatus.Draft),
        new OrderDto("O-003", "C-003", [], OrderStatus.Confirmed)
    };

    var importResult = new ImportResult<OrderDto>(orderDtos, []);
    ImportResult<Order> importedOrders = OrderMapper.FromImportResult(importResult);

    Console.WriteLine($"Прийнято замовлень: {importedOrders.Items.Count}");
    Console.WriteLine($"Помилок: {importedOrders.Errors.Count}");

    foreach (string error in importedOrders.Errors)
        Console.WriteLine($"! {error}");

    Console.WriteLine();
    Console.WriteLine("=== Правило між сутностями ===");

    Customer customer = Customer.Create("C-100", "Іван Петренко", "ivan@example.com");
    var customerOrders = new List<Order>();

    for (int i = 0; i < 5; i++)
        customerOrders.Add(Order.Create(customer.Id));

    try
    {
        OrderRules.CheckOrderLimit(customer, customerOrders);
        customerOrders.Add(Order.Create(customer.Id));
    }
    catch (Exception ex)
    {
        Console.WriteLine(ex.Message);
    }

    return 0;
}

bool storeMode = args.Length == 0 ||
    args.Contains("--store") ||
    args.Contains("--file") ||
    args.Contains("--cache");

if (storeMode)
{
    try
    {
        RunOrderStorage(args, storagePath);
        return 0;
    }
    catch (InvalidDataException ex)
    {
        Console.WriteLine($"Помилка: {ex.Message}");
        return 1;
    }
}

bool mixedMode = args.Length > 0 && args[0].Equals("--mixed", StringComparison.OrdinalIgnoreCase);

string path;

if (mixedMode)
{
    path = args.Length > 1 ? args[1] : Path.Combine("data", "mixed.csv");
}
else
{
    path = args.Length > 0 ? args[0] : Path.Combine("data", "sample.csv");
}

if (!File.Exists(path))
{
    Console.WriteLine($"Файл не знайдено: {Path.GetFullPath(path)}");
    return 1;
}

if (mixedMode)
{
    var skippedLines = new List<string>();
    ImportResult<ImportEntryDto> mixedResult = MixedCsvImporter.Load(path, skippedLines.Add);

    Console.WriteLine($"Завантажено записів: {mixedResult.Items.Count}");

    foreach (ImportEntryDto item in mixedResult.Items.Take(5))
    {
        switch (item)
        {
            case ProductDto product:
                Console.WriteLine($"Товар: {product.Id} {product.Name} {product.Price:F2}");
                break;

            case CustomerDto customer:
                Console.WriteLine($"Клієнт: {customer.Id} {customer.Name} {customer.Email}");
                break;
        }
    }

    if (mixedResult.Errors.Count > 0)
    {
        Console.WriteLine($"Пропущено рядків: {mixedResult.Errors.Count}");

        foreach (string error in skippedLines)
            Console.WriteLine($"! {error}");
    }

    int total = mixedResult.Items.Count + mixedResult.Errors.Count;
    double errorPercent = total == 0 ? 0 : mixedResult.Errors.Count * 100.0 / total;

    Console.WriteLine($"Статистика: усього {total} / прийнято {mixedResult.Items.Count} / пропущено {mixedResult.Errors.Count} / помилок {errorPercent:F1}%");

    return 0;
}

string extension = Path.GetExtension(path).ToLowerInvariant();

ImportResult<ProductDto>? result = extension switch
{
    ".csv" => ProductCsvImporter.Load(path),
    ".json" => ProductJsonImporter.Load(path),
    _ => null
};

if (result is null)
{
    Console.WriteLine($"Непідтримуваний формат файлу: {extension}");
    return 1;
}

Console.WriteLine($"Завантажено записів: {result.Items.Count}");

foreach (ProductDto product in result.Items.Take(5))
    Console.WriteLine($"{product.Id,-6} {product.Name,-24} {product.Price:F2}");

if (result.Errors.Count > 0)
{
    Console.WriteLine($"Пропущено рядків: {result.Errors.Count}");

    foreach (string error in result.Errors)
        Console.WriteLine($"! {error}");
}

int allRecords = result.Items.Count + result.Errors.Count;
double errorsPercent = allRecords == 0 ? 0 : result.Errors.Count * 100.0 / allRecords;

Console.WriteLine($"Статистика: усього {allRecords} / прийнято {result.Items.Count} / пропущено {result.Errors.Count} / помилок {errorsPercent:F1}%");

return 0;

static int ExportOrders(string path)
{
    var store = new FileOrderStore(path);
    IReadOnlyList<Order> orders = File.Exists(path) ? store.List() : SampleData.Orders();

    store.SaveAll(orders);

    Console.WriteLine($"Експортовано {orders.Count} записів.");
    return 0;
}

static async Task<int> ImportOrdersFileAsync(string[] args, string path)
{
    if (args.Length < 2 || args[1].StartsWith("--", StringComparison.Ordinal))
    {
        Console.WriteLine("Вкажіть JSON-файл. Приклад: import data/orders.json");
        return 1;
    }

    string source = Path.GetFullPath(args[1]);
    StringComparison comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    if (source.Equals(path, comparison))
    {
        Console.WriteLine("Вхідний файл і файл сховища мають бути різними.");
        return 1;
    }

    var importer = new JsonOrderImporter();
    IReadOnlyList<Order> orders = await importer.LoadAsync(source);

    var store = new FileOrderStore(path);
    store.SaveAll(orders);

    Console.WriteLine($"Імпортовано {orders.Count} записів.");
    return 0;
}

static void RunOrderStorage(string[] args, string storagePath)
{
    var (service, store) = CompositionRoot.Create(args, storagePath);

    string logPath = Path.Combine(AppContext.BaseDirectory, "logs", "app.log");
    Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);

    int changes = 0;

    void OnOrderChanged(object? sender, OrderChangedEventArgs e)
    {
        string line = e.ToString();
        Console.WriteLine($"[1-й підписник] {line} (лічильник: {changes})");
        File.AppendAllText(logPath, line + Environment.NewLine);
    }

    EventHandler<OrderChangedEventArgs> countHandler = (_, _) =>
    {
        changes++;
        Console.WriteLine($"[2-й підписник] Подій отримано: {changes}");
    };

    service.Changed += OnOrderChanged;
    service.Changed += countHandler;

    Console.WriteLine($"Сховище: {store.GetType().Name}");
    Console.WriteLine();

    try
    {
        Customer customer = Customer.Create("C-100", "Іван Петренко", "ivan@example.com");

        Console.WriteLine("=== Створення замовлення ===");

        Order created = service.CreateOrder(customer);
        service.AddLine(created.Id, "P-101", "Клавіатура", 1299.00m, 1);

        Console.WriteLine($"Подій отримано: {changes}");

        Console.WriteLine();
        Console.WriteLine("=== Перевірка інваріанта ===");

        int beforeError = changes;

        try
        {
            service.AddLine(created.Id, "P-999", "Некоректний товар", 100m, -1);
        }
        catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is DomainException)
        {
            Console.WriteLine($"Помилка: {ex.Message}");
        }

        Console.WriteLine($"Подій після помилки: {changes} (було: {beforeError})");

        Console.WriteLine();
        Console.WriteLine("=== Відписка від події ===");

        service.Changed -= OnOrderChanged;
        service.AddLine(created.Id, "P-102", "Миша", 649.50m, 2);

        Console.WriteLine($"Подій отримано: {changes}");

        service.Confirm(created.Id);

        Console.WriteLine($"Подій після підтвердження: {changes}");
        Console.WriteLine($"Створено замовлення: {created.Id}");

        Console.WriteLine();
        Console.WriteLine("=== Список замовлень ===");

        foreach (Order order in service.All())
            Console.WriteLine(order);

        Console.WriteLine();
        Console.WriteLine("=== Пошук за id ===");

        Order? found = service.Find(created.Id);

        if (found is not null)
            Console.WriteLine($"Знайдено: {found}");

        Console.WriteLine();
        Console.WriteLine("=== Підтверджені замовлення ===");

        IReadOnlyList<Order> confirmedOrders = service.Search(order => order.Status == OrderStatus.Confirmed);

        foreach (Order order in confirmedOrders)
            Console.WriteLine(order);

        Console.WriteLine();
        Console.WriteLine("=== Пошук через Func ===");

        IReadOnlyList<Order> inexpensiveOrders = service.Search(order => order.Total < 1000m);

        foreach (Order order in inexpensiveOrders)
            Console.WriteLine(order);

        Console.WriteLine();
        Console.WriteLine("=== Перевірка помилки ===");

        int beforeMissingId = changes;

        try
        {
            service.Confirm("ORDER-NOT-FOUND");
        }
        catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is DomainException)
        {
            Console.WriteLine($"Помилка: {ex.Message}");
        }

        Console.WriteLine($"Подій після відмови: {changes} (було: {beforeMissingId})");
    }
    catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is DomainException)
    {
        Console.WriteLine($"Помилка: {ex.Message}");
    }
    finally
    {
        service.Changed -= OnOrderChanged;
        service.Changed -= countHandler;
    }

    Console.WriteLine();
    Console.WriteLine("=== Додатково: NotificationSink через DI ===");

    Customer demoCustomer = Customer.Create("C-DI", "Демо", "demo@example.com");

    var consoleService = CompositionRoot.CreateConsoleDemoService();
    consoleService.CreateOrder(demoCustomer);

    string diLogPath = Path.Combine(AppContext.BaseDirectory, "logs", "di.log");
    var fileService = CompositionRoot.CreateFileDemoService(diLogPath);
    fileService.CreateOrder(demoCustomer);

    Console.WriteLine("DI-повідомлення записано у logs/di.log");
}

static void RunReports(string command, string[] args, string storagePath)
{
    var (service, _) = CompositionRoot.Create(args, storagePath);
    IReadOnlyList<Order> orders = service.All();

    switch (command.ToLowerInvariant())
    {
        case "report-top":
            Console.WriteLine("=== Топ-5 клієнтів за сумою замовлень ===");

            foreach (var c in ReportService.TopCustomers(orders, 5))
                Console.WriteLine($"{c.CustomerId,-10} замовлень: {c.Count,3} сума: {c.Total,10:F2}");
            break;

        case "report-high":
            {
                decimal threshold = 1000m;
                int index = Array.FindIndex(args, a => a.Equals("--min", StringComparison.OrdinalIgnoreCase));

                if (index >= 0 && (index + 1 >= args.Length || !decimal.TryParse(args[index + 1], NumberStyles.Number, CultureInfo.InvariantCulture, out threshold)))
                {
                    Console.WriteLine("Неправильна сума. Приклад: report-high --min 1000");
                    break;
                }

                Console.WriteLine($"=== Замовлення дорожчі за {threshold:F2} ===");
                PrintOrders(ReportService.ExpensiveOrders(orders, threshold));
                break;
            }

        case "report-groups":
            Console.WriteLine("=== Групування за статусом ===");
            PrintGroups(ReportService.ByStatus(orders));
            break;

        case "report-sum":
            {
                var t = ReportService.Totals(orders);
                Console.WriteLine($"Замовлень: {t.Count}, загальна сума: {t.Total:F2}, середній чек: {t.Average:F2}, максимум: {t.Max:F2}");
                break;
            }

        case "report-orders":
            Console.WriteLine("=== Топ-5 замовлень ===");
            PrintOrders(ReportService.TopOrders(orders, 5));
            break;

        case "report-join":
            Console.WriteLine("=== Клієнти та їхні замовлення (GroupJoin) ===");

            foreach (var c in ReportService.CustomerOrders(SampleData.Customers(), orders))
                Console.WriteLine($"{c.CustomerId,-8} {c.Name,-15} замовлень: {c.Count,3} сума: {c.Total,10:F2}");
            break;

        case "report-query":
            Console.WriteLine("=== Групування через синтаксис запитів ===");
            PrintGroups(ReportService.ByStatusQuery(orders));
            break;

        case "report-deferred":
            {
                Console.WriteLine("=== Відкладене виконання LINQ ===");

                var d = ReportService.DeferredDemo(orders);

                Console.WriteLine($"До додавання: {d.Before}");
                Console.WriteLine($"Після додавання: {d.After}");
                Console.WriteLine($"У знімку після очищення: {d.Snapshot}");
                Console.WriteLine($"У запиті після очищення: {d.Current}");
                break;
            }

        case "report-bench":
            {
                Console.WriteLine("=== Вимірювання LINQ на 100 000 записів ===");

                var b = ReportService.Benchmark(100000);

                Console.WriteLine($"Без проміжного ToList: {b.WithoutList:F3} мс");
                Console.WriteLine($"Із проміжним ToList: {b.WithList:F3} мс");
                Console.WriteLine($"Результати однакові: {b.Equal}");
                break;
            }

        default:
            Console.WriteLine("Доступні команди:");
            Console.WriteLine("report-top | report-high | report-groups | report-sum");
            Console.WriteLine("report-orders | report-join | report-query | report-deferred | report-bench");
            break;
    }
}

static void PrintOrders(IReadOnlyList<OrderReportLine> lines)
{
    Console.WriteLine($"{"Замовлення",-36} {"Клієнт",-10} {"Сума",10} {"Статус",-10}");

    foreach (var o in lines)
        Console.WriteLine($"{o.OrderId,-36} {o.CustomerId,-10} {o.Total,10:F2} {o.Status,-10}");
}

static void PrintGroups(IReadOnlyList<GroupSummary> groups)
{
    foreach (var g in groups)
        Console.WriteLine($"{g.Key,-12} позицій: {g.Count,3} сумарно: {g.Total,10:F2}");
}

static async Task<int> RunOrderImportAsync(string[] args)
{
    string path = args.Length > 1 && !args[1].StartsWith("--", StringComparison.Ordinal) ? args[1] : Path.Combine("data", "orders.json");

    using var userCts = new CancellationTokenSource();
    using var timeoutCts = new CancellationTokenSource();
    using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(userCts.Token, timeoutCts.Token);

    int timeoutIndex = Array.FindIndex(args, a => a.Equals("--timeout", StringComparison.OrdinalIgnoreCase));

    if (timeoutIndex >= 0)
    {
        if (timeoutIndex + 1 >= args.Length || !int.TryParse(args[timeoutIndex + 1], out int milliseconds) || milliseconds <= 0)
        {
            Console.WriteLine("Вкажіть тайм-аут у мілісекундах");
            return 1;
        }

        timeoutCts.CancelAfter(milliseconds);
    }

    ConsoleCancelEventHandler handler = (_, e) =>
    {
        e.Cancel = true;
        userCts.Cancel();
    };

    Console.CancelKeyPress += handler;

    try
    {
        if (args.Contains("--cancel"))
            userCts.Cancel();

        var service = new OrderService(new InMemoryOrderStore());
        var importer = new JsonOrderImporter();

        int added;

        if (args[0].Equals("import-stream", StringComparison.OrdinalIgnoreCase))
        {
            added = await service.ImportStreamingAsync(importer, path, new ImportProgress(), linkedCts.Token);
        }
        else
        {
            added = await service.ImportAsync(importer, path, new ImportProgress(), linkedCts.Token);
            Console.WriteLine();
        }

        Console.WriteLine($"Імпортовано записів: {added}");
        return 0;
    }
    catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested && !userCts.IsCancellationRequested)
    {
        Console.WriteLine("Імпорт скасовано.");
        Console.WriteLine("Причина: тайм-аут.");
        return 0;
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine("Імпорт скасовано.");
        return 0;
    }
    catch (DomainException ex)
    {
        Console.WriteLine($"Дані відхилено: {ex.Message}");
        return 1;
    }
    catch (FileNotFoundException)
    {
        Console.WriteLine($"Файл не знайдено: {path}");
        return 1;
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"Помилка JSON: {ex.Message}");
        return 1;
    }
    catch (IOException ex)
    {
        Console.WriteLine($"Помилка читання файлу: {ex.Message}");
        return 1;
    }
    finally
    {
        Console.CancelKeyPress -= handler;
    }
}

static void GenerateLargeOrders(string outputPath, int count)
{
    Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

    using var writer = new StreamWriter(outputPath);
    writer.Write("[");

    for (int i = 1; i <= count; i++)
    {
        if (i > 1)
            writer.Write(",");

        var order = new
        {
            Id = $"ORD-DEMO-{i:D6}",
            CustomerId = $"C-DEMO-{i:D6}",
            Lines = new[]
            {
                new { ProductId = "P-001", Name = "Кабель", Price = 100m, Quantity = 1 }
            },
            Status = 0
        };

        writer.Write(JsonSerializer.Serialize(order));
    }

    writer.Write("]");
}

sealed class ImportProgress : IProgress<int>
{
    private int _lastPercent;

    public void Report(int value)
    {
        if (value < 0) value = 0;
        if (value > 100) value = 100;

        int current = value / 10 * 10;

        if (current <= _lastPercent) return;
        _lastPercent = current;

        string bar = "";
        for (int i = 1; i <= 10; i++)
        {
            bar += (i <= current / 10) ? "|" : " ";
        }

        Console.Write($"\rПрогрес імпорту: [{bar}] {current}%");

        if (current == 100) Console.WriteLine();
    }
}
