# CrossApp

Наскрізний проєкт з крос-платформного програмування.

Предметна область: Замовлення. Сутності: Customer, Product, Order, OrderLine.

Призначення: оформлення замовлень, підрахунок сум, зберігання даних та обробка подій.

## Середовище

- .NET SDK 10.0.303
- Windows 11 x64
- RID: win-x64
- VS Code
- C# Dev Kit
- Git

## Структура solution

```text
CrossApp/
├── CrossApp.slnx
├── README.md
├── .gitignore
├── .editorconfig
├── Directory.Build.props
├── data/
│   ├── sample.csv
│   ├── sample.json
│   ├── mixed.csv
│   └── orders.json
├── screenshots/
│   └── orders.png
├── src/
│   ├── Contracts/
│   │   └── Contracts.csproj
│   ├── Core/
│   │   ├── Core.csproj
│   │   ├── SampleData.cs
│   │   ├── Abstractions/
│   │   ├── Domain/
│   │   ├── Dto/
│   │   ├── Events/
│   │   ├── Import/
│   │   ├── Services/
│   │   └── Storage/
│   ├── Infrastructure/
│   │   ├── Infrastructure.csproj
│   │   ├── EfOrderStore.cs
│   │   ├── Persistence/
│   │   └── Migrations/
│   ├── Cli/
│   │   ├── Cli.csproj
│   │   ├── Program.cs
│   │   ├── CompositionRoot.cs
│   │   ├── StoreFactory.cs
│   │   └── Notifications/
│   ├── Api/
│   │   ├── Api.csproj
│   │   ├── Program.cs
│   │   ├── Api.http
│   │   ├── Endpoints/
│   │   ├── Errors/
│   │   └── Validation/
│   └── Web/
│       ├── Web.csproj
│       ├── Program.cs
│       ├── Components/
│       └── Services/
└── tests/
    ├── Core.Tests/
    │   ├── Core.Tests.csproj
    │   └── ArchitectureTests.cs
    └── Api.Tests/
        └── Api.Tests.csproj
```

## Архітектура

```text
Core           - незалежний проєкт
Infrastructure -> Core
Api            -> Core, Infrastructure, Contracts
Cli            -> Core
Web            -> Contracts, HTTP API
Contracts      - незалежний проєкт
Core.Tests     -> Core
Api.Tests      -> Api
```

Core містить доменні сутності, бізнес-правила, інтерфейси та сховища для Cli.
Infrastructure реалізує доступ до бази даних через EF Core та SQLite.
Api обробляє HTTP-запити та перетворює сутності на DTO.
Contracts містить спільні DTO для Api та Web.
Cli працює безпосередньо з Core, а Web отримує дані через HTTP API.
Загальна сума замовлення обчислюється в Core та передається клієнту через DTO.

## Сутності

Головна сутність: Order.

Пов'язані сутності: OrderLine і Customer.

Order містить ідентифікатор замовлення, ідентифікатор клієнта, список рядків замовлення, загальну суму та стан замовлення.

### Інваріанти

- CustomerId не може бути порожнім.
- ProductId і назва товару не можуть бути порожніми.
- Кількість у рядку має бути більшою за нуль.
- Ціна не може бути від'ємною.
- Рядки можна додавати тільки до замовлення у стані Draft.
- Порожнє замовлення не можна підтвердити.
- Підтверджене або скасоване замовлення не можна змінювати.
- Клієнт не може мати більше 5 активних замовлень.

Для стану замовлення використовуються Draft, Confirmed і Cancelled.

Для збереження і відновлення сутностей використовуються ToDto і FromDto.

OrderMapper перетворює ImportResult<OrderDto> у ImportResult<Order>, зберігаючи записи, що пройшли перевірки, та повідомлення про помилки.

## Сервісний шар і сховища

Для роботи із замовленнями використовується інтерфейс IOrderStore.

Він містить основні операції:

- List - отримання всіх замовлень.
- GetById - пошук замовлення за ID.
- Add - додавання нового замовлення.
- Update - оновлення замовлення.
- Remove - видалення замовлення.

Реалізовано два основні способи зберігання:

- InMemoryOrderStore - зберігає дані тільки в оперативній пам'яті.
- FileOrderStore - зберігає дані у файлі data/orders.json у форматі JSON.

CachingOrderStore приймає інший IOrderStore та додає кешування без зміни основного контракту.

Для виконання операцій із замовленнями використовується OrderService.

OrderService залежить від IOrderStore, тому не прив'язаний до конкретного способу зберігання даних.

### Composition Root і фабрика

Для створення сервісів та передавання залежностей використовується CompositionRoot.

StoreFactory відповідає за вибір реалізації IOrderStore залежно від аргументів запуску.

CompositionRoot створює OrderService та передає залежності через конструктор.

Схема залежностей:

```text
Cli -> CompositionRoot -> OrderService -> IOrderStore
              |                           ├── InMemoryOrderStore
              |                           ├── FileOrderStore
              |                           └── CachingOrderStore
              |
              └── StoreFactory -> IOrderStore
```

Для додаткового завдання також підтримується передавання INotificationSink через конструктор OrderService.

## Події та делегати

У OrderService реалізовано подію Changed типу EventHandler<OrderChangedEventArgs> для повідомлення про зміни стану замовлень.

Визначено такі типи подій:

- OrderCreated - створення замовлення.
- LineAdded - додавання товарної позиції.
- OrderConfirmed - підтвердження замовлення.
- OrderCancelled - скасування замовлення.
- OrderRemoved - видалення замовлення.

OrderChangedEventArgs містить OrderId, Kind, LinesCount, Total та At.

Подія викликається через приватний метод OnChanged після успішної зміни стану. У разі порушення інваріанта подія не виникає.

### Підписники

У Cli реалізовано два підписники:

- OnOrderChanged - виведення повідомлень у консоль та запис до logs/app.log.
- Лямбда-вираз - підрахунок отриманих подій через змінну changes.

Підписка виконується оператором +=, відписка - оператором -=.

Після відписки OnOrderChanged другий підписник продовжує працювати, але нові повідомлення не записуються до app.log.

### Делегати

В OrderService реалізовано пошук із параметром Func<Order, bool>, який дозволяє передавати критерій відбору замовлень.

У MixedCsvImporter.Load додано необов'язковий параметр Action<string> для повідомлень про пропущені рядки під час імпорту.

### Dependency Injection

Для обробки повідомлень реалізовано інтерфейс INotificationSink із двома реалізаціями:

- ConsoleSink - виведення повідомлень у консоль.
- FileSink - запис повідомлень до файлу.

Залежність передається до OrderService через конструктор.

Створення сервісів виконується через CompositionRoot.

### Журналювання

Повідомлення зберігаються у файлах:

- logs/app.log - журнал підписника Changed.
- logs/di.log - журнал FileSink.

Шляхи формуються через Path.Combine та AppContext.BaseDirectory, а каталоги створюються автоматично.

Для стандартного запуску файли розміщуються у:

```text
src/Cli/bin/Debug/net10.0/logs/
```

## Запуск

Збірка solution:

```bash
dotnet build
```

### Запуск зі сховищем у пам'яті

```bash
dotnet run --project src/Cli
```

У цьому режимі використовується InMemoryOrderStore.

Дані, створені під час роботи програми, не зберігаються після завершення.

Також демонструються події, підписники, відписка, журналювання та пошук через Func.

### Запуск із файловим сховищем

```bash
dotnet run --project src/Cli -- --file
```

У цьому режимі використовується FileOrderStore.

Дані зберігаються у:

```text
data/orders.json
```

Після повторного запуску попередні записи залишаються у файлі.

### Запуск із кешем

```bash
dotnet run --project src/Cli -- --cache
```

У цьому режимі використовується CachingOrderStore поверх InMemoryOrderStore.

### Запуск файлового сховища з кешем

```bash
dotnet run --project src/Cli -- --file --cache
```

У цьому режимі CachingOrderStore працює поверх FileOrderStore, тому дані також зберігаються у orders.json.

### Запуск сценарію замовлень

```bash
dotnet run --project src/Cli -- --order
```

У цьому режимі перевіряються доменні сутності, інваріанти, стани замовлень і перетворення DTO.

## Імпорт даних

Основний формат CSV:

```text
id;name;price
P-xxx;name;price
```

Програма завантажує коректні записи, а пошкоджені рядки пропускає та виводить номер рядка і причину помилки.

Підтримуються:

- CSV
- JSON
- змішані записи Product і Customer

### Запуск CSV

```bash
dotnet run --project src/Cli -- data/sample.csv
```

### Запуск JSON

```bash
dotnet run --project src/Cli -- data/sample.json
```

### Запуск змішаного CSV

```bash
dotnet run --project src/Cli -- --mixed data/mixed.csv
```

Під час змішаного імпорту використовується Action<string> для повідомлень про пропущені рядки.

## Публікація (Publish)

### Команди збірки публікаційних артефактів

Windows x64 - Framework-dependent:

```bash
dotnet publish src/Cli -c Release -r win-x64 --self-contained false
```

Windows x64 - Self-contained:

```bash
dotnet publish src/Cli -c Release -r win-x64 --self-contained true
```

Windows x64 - Single File:

```bash
dotnet publish src/Cli -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

Windows x64 - Trimmed:

```bash
dotnet publish src/Cli -c Release -r win-x64 --self-contained true -p:PublishTrimmed=true
```

Linux x64 - Self-contained:

```bash
dotnet publish src/Cli -c Release -r linux-x64 --self-contained true
```

### Запуск опублікованих додатків

Windows:

```bash
.\src\Cli\bin\Release\net10.0\win-x64\publish\Cli.exe
.\src\Cli\bin\Release\net10.0\win-x64\publish\Cli.exe data\sample.json
.\src\Cli\bin\Release\net10.0\win-x64\publish\Cli.exe --mixed data\mixed.csv
.\src\Cli\bin\Release\net10.0\win-x64\publish\Cli.exe --order
.\src\Cli\bin\Release\net10.0\win-x64\publish\Cli.exe --file
.\src\Cli\bin\Release\net10.0\win-x64\publish\Cli.exe --cache
.\src\Cli\bin\Release\net10.0\win-x64\publish\Cli.exe --file --cache
```

Linux:

```bash
./src/Cli/bin/Release/net10.0/linux-x64/publish/Cli
./src/Cli/bin/Release/net10.0/linux-x64/publish/Cli data/sample.json
./src/Cli/bin/Release/net10.0/linux-x64/publish/Cli --mixed data/mixed.csv
./src/Cli/bin/Release/net10.0/linux-x64/publish/Cli --order
./src/Cli/bin/Release/net10.0/linux-x64/publish/Cli --file
./src/Cli/bin/Release/net10.0/linux-x64/publish/Cli --cache
./src/Cli/bin/Release/net10.0/linux-x64/publish/Cli --file --cache
```

## Self-contained vs Framework-dependent

### Framework-dependent

Публікує скомпільований код застосунку та необхідні залежності.

Вимагає встановленого .NET Runtime відповідної версії (.NET 10).

Перевагою є мінімальний розмір публікації. Недоліком є залежність від встановленого середовища виконання.

### Self-contained (автономний)

Публікує застосунок разом із середовищем виконання .NET під конкретний RID (Runtime Identifier).

Не потребує встановленого .NET Runtime на цільовій машині.

Перевагою є автономність застосунку. Недоліком є більший розмір публікації.

## Порівняння режимів публікації

Результати попередніх вимірювань:

| RID | Режим | Розмір publish | Кількість файлів | Потрібен runtime |
|---|---|---:|---:|---|
| win-x64 | Framework-dependent | ~0.21 МБ | 7 | Так (.NET 10) |
| win-x64 | Self-contained | 77.11 МБ | 194 | Ні |
| win-x64 | Single File (Self-contained) | 70.16 МБ | 3 | Ні |
| win-x64 | PublishTrimmed (Self-contained) | 19.44 МБ | 35 | Ні |
| linux-x64 | Self-contained | 80.00 МБ | 195 | Ні |


## Звіти через LINQ

Для аналізу замовлень додано ReportService, який працює з IEnumerable<Order> і не залежить від реалізації сховища. Результати повертаються через record-DTO.

Реалізовано такі запити:

- TopCustomers - топ-5 клієнтів за сумою замовлень (GroupBy, Select, Sum, TopBy).
- ExpensiveOrders - замовлення дорожчі за задану суму (Where, OrderByDescending, ThenBy, Select).
- ByStatus - групування за статусом (GroupBy, Count, Sum).
- Totals - кількість замовлень, загальна сума, середній чек і максимальна сума (Sum, Average, Max).
- TopOrders - топ-5 замовлень за сумою.

Для однакового порядку результатів використовується додаткове сортування за ідентифікатором.

### Відкладене виконання

У методі DeferredDemo запит Where створюється без негайного виконання. Перший виклик Count() повертає 12 замовлень, а після додавання нового замовлення другий виклик повертає 13, оскільки запит виконується повторно. Метод ToList() створює окремий список із 13 елементів. Після очищення джерела цей список зберігає свої елементи, тоді як повторне виконання початкового запиту повертає 0.

### Додаткові завдання

Для об'єднання клієнтів і замовлень використано GroupJoin. Результат містить ідентифікатор і назву клієнта, кількість замовлень та їхню загальну суму.

Створено власний метод-розширення TopBy<T>, який використовується у TopCustomers і TopOrders.

Метод ByStatusQuery реалізує групування через синтаксис запитів LINQ (from, group, into, select). Методний синтаксис зручніший для послідовного застосування операторів, а синтаксис запитів робить структуру групування більш наочною. Обидва варіанти повертають однакові результати.

Для порівняння швидкодії використано Stopwatch і 100 000 згенерованих замовлень. Середній час п'яти вимірювань без проміжного ToList() становив 19,156 мс, із проміжним ToList() - 22,296 мс. Результати обчислень збіглися. Час виконання може відрізнятися залежно від умов запуску.


### Запуск звітів

Для запуску звітів використовуються такі команди:

```bash
dotnet run --project src/Cli -- report-top
dotnet run --project src/Cli -- report-high --min 1000
dotnet run --project src/Cli -- report-groups
dotnet run --project src/Cli -- report-sum
dotnet run --project src/Cli -- report-orders
dotnet run --project src/Cli -- report-join
dotnet run --project src/Cli -- report-query
dotnet run --project src/Cli -- report-deferred
dotnet run --project src/Cli -- report-bench
```

Призначення команд:

- `report-top` - топ-5 клієнтів за сумою замовлень.
- `report-high` - замовлення із сумою понад задане значення.
- `report-groups` - групування замовлень за статусом.
- `report-sum` - загальна сума, середній чек і максимальна сума замовлення.
- `report-orders` - топ-5 замовлень за сумою.
- `report-join` - об'єднання клієнтів і замовлень через GroupJoin.
- `report-query` - групування через синтаксис запитів LINQ.
- `report-deferred` - демонстрація відкладеного виконання LINQ.
- `report-bench` - порівняння швидкодії LINQ на 100 000 записів.


Усі запити виконуються через LINQ to Objects. Логіка звітів розміщена в Core, а Cli відповідає за вибір команди та виведення результатів.


## Асинхронний імпорт і тестування (ЛР №8)

Реалізовано асинхронний імпорт замовлень із JSON через `JsonOrderImporter` та `OrderService.ImportAsync`. Додано `CancellationToken` для скасування операцій, `DomainException` для порушень бізнес-правил та перевірку повторного імпорту без дублювання записів.

Додатково реалізовано потоковий імпорт через `IAsyncEnumerable<Order>`, тайм-аут зі зв'язаними токенами та відображення прогресу через `IProgress<int>`.

### Запуск

Звичайний імпорт:

```bash
dotnet run --project src/Cli -- import-orders data/orders.json
```

Потоковий імпорт:

```bash
dotnet run --project src/Cli -- import-stream data/orders.json
```

Перевірка скасування:

```bash
dotnet run --project src/Cli -- import-orders data/orders.json --cancel
```

Запуск тестів:

```bash
dotnet test CrossApp.slnx
```

Перевірка покриття:

```bash
dotnet test CrossApp.slnx --collect:"XPlat Code Coverage"
```

### Результати перевірки

Додано проєкт `tests/Core.Tests` із 13 тестами на основі xUnit. Перевірено бізнес-правила замовлень, події `Changed`, звіти LINQ, асинхронний імпорт, обробку помилок та скасування операцій.

Усі 13 тестів пройдено успішно. Покриття рядків `Core` становить 31,91%. Частина коду залишилася непокритою тестами, оскільки основну увагу приділено перевірці бізнес-правил та асинхронних операцій.

## Шляхи, JSON, конфігурація, Secrets

Реалізовано завантаження конфігурації з appsettings.json, перевизначення налаштувань змінними середовища та використання user-secrets. Для файлового сховища замовлень реалізовано кросплатформні шляхи й атомарний запис JSON через .tmp та File.Move.

### Профілі конфігурації

| Параметр | Development | Production |
|---|---|---|
| EnvironmentName | Development | Production |
| Logging:MinimumLevel | Debug | Information |
| Storage:DataPath | data | data |
| Storage:FileName | orders-store.json | orders-store.json |
| Orders:Currency | UAH | UAH |

Основні ключі:
- `EnvironmentName` — назва середовища;
- `Logging:MinimumLevel` — рівень логування;
- `Storage:DataPath` — каталог збереження даних;
- `Storage:FileName` — назва JSON-файлу;
- `Orders:Currency` — валюта замовлень;
- `Integration:ApiKey` — навчальний секретний ключ.

Порядок джерел конфігурації: appsettings.json → appsettings.{Environment}.json → user-secrets → змінні середовища CROSSAPP_ → аргументи конфігурації.

### Змінні середовища

**PowerShell (Windows):**

Вибір профілю Production:

```powershell
$env:CROSSAPP_ENVIRONMENT = "Production"
dotnet run --project src/Cli -- export
Remove-Item Env:CROSSAPP_ENVIRONMENT
```

Зміна каталогу даних:

```powershell
$env:CROSSAPP_DATA_PATH = "$HOME\crossapp-lab09"
dotnet run --project src/Cli -- export
Remove-Item Env:CROSSAPP_DATA_PATH
```

**bash (Linux/macOS):**

```bash
CROSSAPP_ENVIRONMENT=Production dotnet run --project src/Cli -- export
CROSSAPP_DATA_PATH="$HOME/crossapp-lab09" dotnet run --project src/Cli -- export
```

Вкладений ключ `Storage:DataPath` також можна перевизначити через `CROSSAPP_Storage__DataPath`.

### User-secrets

Ініціалізація та встановлення навчального ключа:

```bash
dotnet user-secrets init --project src/Cli
dotnet user-secrets set "Integration:ApiKey" "local-dev-key" --project src/Cli
```

Секрет зберігається поза Git-репозиторієм:
- Windows: `%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\secrets.json`
- Linux/macOS: `~/.microsoft/usersecrets/<UserSecretsId>/secrets.json`

У консолі відображаються лише наявність ключа та його довжина, без самого значення.

### Імпорт, експорт і тестування

```bash
dotnet run --project src/Cli -- export
dotnet run --project src/Cli -- import data/orders.json
dotnet build CrossApp.slnx
dotnet test CrossApp.slnx
```

Під час перевірки експортовано 20 замовлень, імпортовано 10 записів, підтверджено зміну каталогу через CROSSAPP_DATA_PATH та однаковий шлях до сховища під час запуску з різних робочих каталогів. Усі 13 наявних модульних тестів завершилися успішно.

## Minimal API

Реалізовано HTTP API для роботи із замовленнями на основі Core. Використано DTO, DI, FluentValidation, ProblemDetails, OpenAPI та Scalar.

### Запуск

```powershell
dotnet build
dotnet test
dotnet run --project src/Api --urls http://localhost:5080
```

- API: http://localhost:5080
- Scalar: http://localhost:5080/scalar/v1
- OpenAPI: http://localhost:5080/openapi/v1.json

### Маршрути

| Метод | Маршрут | Призначення | Коди відповіді |
|---|---|---|---|
| GET | /api/v1/orders | Список замовлень | 200, 400 |
| GET | /api/v1/orders/{id} | Отримання замовлення | 200, 404 |
| POST | /api/v1/orders | Створення замовлення | 201, 400, 409 |
| PUT | /api/v1/orders/{id} | Оновлення замовлення | 200, 400, 404, 409 |
| DELETE | /api/v1/orders/{id} | Видалення замовлення | 204, 404 |
| GET | /api/v1/orders/{id}/total | Загальна сума замовлення | 200, 404 |

### Версіонування API

Маршрути роботи із замовленнями використовують префікс `/api/v1/orders`. Сумісні зміни вносяться в межах поточної версії API. У разі несумісних змін контракту створюватиметься нова версія `/api/v2/`, а попередня версія підтримуватиметься протягом перехідного періоду.

### Обробка помилок

Для JSON використовується camelCase. Помилки валідації повертаються зі статусом 400 та полем errors, відсутність замовлення - зі статусом 404, порушення бізнес-правил - зі статусом 409.

Усі ці помилки повертаються у форматі ProblemDetails. Вебклієнт отримує повідомлення про помилки з полів detail, title та errors. У середовищі Production стек викликів не передається клієнту.

### Приклади curl (PowerShell 7.3+)

Отримання списку:

```powershell
curl.exe -i http://localhost:5080/api/v1/orders
```

Створення замовлення:

```powershell
curl.exe -i -X POST http://localhost:5080/api/v1/orders -H "Content-Type: application/json" -d '{"customerId":"C-001","lines":[{"productId":"P-001","name":"Mouse","price":500,"quantity":2}]}'
```

Перевірка валідації:

```powershell
curl.exe -i -X POST http://localhost:5080/api/v1/orders -H "Content-Type: application/json" -d '{"customerId":"","lines":[]}'
```

Перевірка відсутнього замовлення:

```powershell
curl.exe -i http://localhost:5080/api/v1/orders/UNKNOWN-ID
```

Пагінація та пошук:

```powershell
curl.exe -i "http://localhost:5080/api/v1/orders?page=1&pageSize=20&search=C-001"
```

Для перевірки CRUD використовується Scalar або файл `src/Api/Api.http`.

Сховище `EfOrderStore` зареєстровано в DI як Scoped через інтерфейс `IOrderStore`. OpenAPI та Scalar доступні в середовищі `Development` або коли ввімкнено `OpenApi:Enabled`. У Docker Compose цей параметр задано як `OpenApi__Enabled=true`.

### Додаткові завдання

1. Пагінація та пошук за ID замовлення або клієнта.
2. Валідація DTO через FluentValidation та AddEndpointFilter.
3. Обробка DomainException з поверненням 409 Conflict.
4. Інтеграційні тести через WebApplicationFactory.

Запуск інтеграційних тестів:

```powershell
dotnet test tests/Api.Tests
```

## EF Core + SQLite

Для зберігання замовлень використовується SQLite.
Доступ до бази даних реалізовано в проєкті Infrastructure
через інтерфейс IOrderStore.

Таблиці Orders та OrderLines пов'язані відношенням 1:N
з каскадним видаленням.

Файл БД: `src/Api/data/app.db`.

Рядок підключення в appsettings.json:

```json
"ConnectionStrings": {
  "AppDb": "Data Source=data/app.db"
}
```

### Створення міграції

```powershell
dotnet ef migrations add InitialCreate --project src/Infrastructure --startup-project src/Api
```

### Застосування міграцій

```powershell
dotnet ef database update --project src/Infrastructure --startup-project src/Api
```

### Скидання бази даних

```powershell
dotnet ef database drop --force --project src/Infrastructure --startup-project src/Api
dotnet ef database update --project src/Infrastructure --startup-project src/Api
```

При скиданні БД усі записи видаляються.

### Запуск API

```powershell
dotnet run --project src/Api --urls http://localhost:5080
```

Scalar UI: http://localhost:5080/scalar/v1

## Вебінтерфейс Blazor

Проєкт Web створено за шаблоном Blazor Web App у режимі Interactive Server. Код компонентів виконується на сервері Web, а взаємодія з браузером здійснюється через SignalR.

Для роботи з Api використовується типізований OrdersApiClient, зареєстрований через AddHttpClient. Web не залежить від Infrastructure та отримує дані лише через HTTP API.

### Запуск

У першому терміналі:

```powershell
dotnet run --project src/Api --urls http://localhost:5080
```

У другому терміналі:

```powershell
dotnet run --project src/Web --urls http://localhost:5090
```

- Api: http://localhost:5080
- Scalar: http://localhost:5080/scalar/v1
- Web: http://localhost:5090/orders

### Конфігурація

| Файл | Ключ | Значення |
|---|---|---|
| src/Web/appsettings.json | Api:BaseUrl | http://localhost:5080 |
| src/Api/appsettings.json | Cors:WebOrigin | http://localhost:5090 |

CORS потрібен для запитів із браузера до Api у режимі WebAssembly. У режимі Interactive Server запити виконуються між серверами Web та Api, тому CORS для них не потрібен.

### Спільні DTO

Проєкт Contracts містить спільні DTO для Api та Web. Перевагою є відсутність дублювання класів та однакова структура даних. Недоліком є залежність обох проєктів від спільної бібліотеки, через що зміна DTO може потребувати оновлення обох проєктів.

### Список замовлень

![Список замовлень](screenshots/orders.png)

## Запуск у Docker

Потрібен запущений Docker з підтримкою Compose та Linux-контейнерів. Для багатоплатформної збірки потрібен Buildx. Команди виконуються з кореня CrossApp.

```powershell
docker compose up --build
```

Запуск у фоновому режимі:

```powershell
docker compose up --build -d
```

За типових портів доступні:

- Базова адреса Api - <http://localhost:8080>
- Перевірка стану Api - <http://localhost:8080/health>
- Scalar - <http://localhost:8080/scalar/v1>
- Список замовлень у Web - <http://localhost:8081/orders>

Для перегляду стану контейнерів, журналів і розмірів образів:

```powershell
docker compose ps
docker compose logs -f api
docker compose logs -f web
docker images
```

### Налаштування портів і бази даних

У `.env.example` наведено типові параметри. Щоб змінити їх локально, створіть `.env` із цього зразка, якщо файла ще немає. `.env.example` зберігається в Git, а `.env` залишається локальним.

```powershell
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
```

| Змінна | Типове значення | Призначення |
|---|---|---|
| `API_PORT` | `8080` | Порт Api на хості |
| `WEB_PORT` | `8081` | Порт Web на хості |
| `DB_NAME` | `app.db` | Назва файла SQLite у `./data` |

Якщо порт зайнятий, змініть `API_PORT` або `WEB_PORT` у `.env` і виконайте `docker compose up -d --no-build`. Наприклад, після зміни `API_PORT` на `8090` запити з хоста слід надсилати на `http://localhost:8090`. Внутрішній порт Api залишається `8080`.

| Змінна середовища в Compose | Призначення |
|---|---|
| `Api__BaseUrl` | Адреса Api для клієнта Web. `http://api:8080` використовує ім’я сервісу `api` та його внутрішній порт у мережі Compose. |
| `Cors__WebOrigin` | Дозволене джерело браузерних запитів до Api. Compose формує його з `WEB_PORT`, типово `http://localhost:8081`. |
| `ConnectionStrings__AppDb` | Рядок підключення EF Core до SQLite. Типово `Data Source=/app/data/app.db`. |
| `OpenApi__Enabled` | Вмикає OpenAPI та Scalar в Api. У Compose задано `true`. |

Під час запуску Api викликає `Database.Migrate()` і застосовує потрібні міграції EF Core. Bind mount `./data:/app/data` підключає каталог із хоста до контейнера Api. За типових налаштувань файл SQLite зберігається на хості в `./data/app.db`.

```powershell
docker compose down
docker compose down -v
```

`docker compose down` видаляє контейнери та мережу проєкту. Параметр `-v` додатково видаляє іменовані томи, оголошені в Compose, і анонімні томи, підключені до контейнерів. Каталог `./data` підключено через bind mount, тому файл SQLite залишається на хості після обох команд.

### Багатоплатформна збірка та публікація Api

Збірка для `linux/amd64` і `linux/arm64`:

```powershell
docker buildx build --platform linux/amd64,linux/arm64 -t crossapp-api:lab14 .
```

Для публікації увійдіть у GitHub Container Registry через `docker login ghcr.io`. У полі пароля використовується персональний токен доступу GitHub із дозволом `write:packages`.

```powershell
docker buildx build --platform linux/amd64,linux/arm64 -t ghcr.io/vladus-cpu/crossapp-api:lab14 --push .
```

Пакет `crossapp-api` має статус Private. Для перегляду маніфестів або завантаження образу потрібен авторизований обліковий запис із доступом до пакета. Токен для читання повинен мати дозвіл `read:packages`.

```powershell
docker buildx imagetools inspect ghcr.io/vladus-cpu/crossapp-api:lab14
```

## Форматування та перевірка коду

Правила форматування визначено у файлі `.editorconfig`. Спільні параметри компіляції та аналізаторів винесено в `Directory.Build.props`. Попередження компіляції розглядаються як помилки.

Для перевірки залежностей Core:

```powershell
dotnet list src/Core/Core.csproj reference
dotnet list src/Core/Core.csproj package
```

Для форматування, збірки та тестування:

```powershell
dotnet format
dotnet format --verify-no-changes
dotnet build -warnaserror
dotnet test
```

У проєкті Core.Tests додано архітектурний тест, який перевіряє відсутність залежностей збірки Core від EF Core, ASP.NET Core та зовнішніх шарів системи.