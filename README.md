# CrossApp — Практикум з крос-платформного програмування

**Поточний етап — лабораторна №12 (основні та всі додаткові завдання).**

**Студент:** Студинський Артур, група ФЕІ-35  
**Семестровий проєкт:** Наскрізна розробка модульної системи обліку (тижні 1–16).

---

## 1. Предметна область (Domain)

* **Назва:** Склад (Warehouse Management System — продовольчі товари METRO).
* **Призначення:** Облік товарів на складі, контроль залишків, надходжень та переміщень між складськими локаціями.
* **Ключові сутності:**
  * `Product` — товар або номенклатурна позиція складу.
  * `StockBatch` — партія товару з інформацією про кількість та дату надходження.
  * `Warehouse` — склад або складська локація.
  * `Movement` — операція надходження, переміщення або списання товарів.

---

## 2. Архітектура та структура рішення (Solution)

Консольний застосунок і HTTP API використовують спільний доменний шар.

```text id="1dvvan"
CrossApp/
├── CrossApp.slnx
├── README.md
├── .gitignore
├── data/
│   ├── sample.csv
│   ├── correct.csv
│   ├── sample.json
│   └── mixed.csv
└── src/
    ├── Core/
    │   ├── Core.csproj
    │   ├── EnvironmentInfo.cs
    │   ├── Dto/
    │   │   ├── ImportEntityDto.cs
    │   │   ├── ProductDto.cs
    │   │   ├── WarehouseDto.cs
    │   │   └── ImportResult.cs
    │   └── Import/
    │       ├── ProductCsvImporter.cs
    │       ├── ProductJsonImporter.cs
    │       └── MixedCsvImporter.cs
    ├── Api/
    │   ├── Api.csproj
    │   ├── Program.cs
    │   └── Api.http
    └── Cli/
        ├── Cli.csproj
        └── Program.cs
```

### Призначення компонентів

* **`src/Core` (Class Library):**
  * містить DTO-моделі та логіку імпорту;
  * містить інформацію про середовище виконання;
  * компілюється у `.dll`;
  * не залежить від `Cli`.

* **`src/Cli` (Console Application):**
  * обробляє аргументи командного рядка;
  * перевіряє існування файлу;
  * вибирає потрібний імпортер;
  * виводить записи, помилки та статистику.

* **Правило залежностей:** `Cli → Core`.

---

## 3. Інструкція зі збірки та запуску

### Збірка всієї системи

```bash id="wyu45b"
dotnet build
```

### Збірка бібліотеки Core

```bash id="b9i1ow"
dotnet build src/Core/Core.csproj
```

### Основні сценарії запуску

```bash id="xm9x73"
# Імпорт стандартного CSV-файлу
dotnet run --project src/Cli

# Імпорт коректного CSV-файлу
dotnet run --project src/Cli -- data/correct.csv

# Імпорт JSON-файлу
dotnet run --project src/Cli -- data/sample.json

# Імпорт змішаного CSV
dotnet run --project src/Cli -- data/mixed.csv

# Перегляд інформації про середовище
dotnet run --project src/Cli -- --info
```

---

## 4. Формати даних та імпорт

* **Кодування:** UTF-8.
* **Роздільник CSV:** `;`.
* **Основний формат:**

```text id="9dj7vn"
id;sku;name;unit;quantity
```

Приклад:

```text id="ktsb37"
P-001;ARO-MILK-900;Молоко ARO 2.5% 900мл;шт;48
```

Для представлення даних використовуються `record`-типи:

* `ProductDto` — інформація про товар;
* `WarehouseDto` — інформація про склад;
* `ImportResult<T>` — успішно імпортовані записи та список помилок.

Розбір CSV реалізовано через `switch expression` і pattern matching. Використовуються list patterns, property patterns, `or`, `when` та `TryParse`.

Пошкоджений рядок не припиняє весь імпорт. Помилка додається до списку `Errors` разом із номером рядка.

Приклад статистики:

```text id="6tptbd"
Статистика: усього 13 / прийнято 10 / пропущено 3 / помилок 23,08%
```

### Додаткові завдання

Реалізовано:

* імпорт JSON через `System.Text.Json`;
* змішаний CSV:
  * `P` — товар;
  * `W` — склад;
* статистику імпорту: усього / прийнято / пропущено / % помилок.

---

## 5. Дослідження режимів публікації (.NET Publish)

Під час попередніх лабораторних робіт досліджено способи публікації застосунку для `win-x64`.

| Режим публікації | Розмір каталогу | Потрібен .NET Runtime |
| :--- | ---: | :---: |
| **Framework-dependent** | ≈ 199 КБ | Так |
| **Self-contained** | ≈ 76.6 МБ | Ні |
| **Single-File** | ≈ 70.1 МБ | Ні |
| **Trimmed Single-File** | ≈ 12.5 МБ | Ні |

### Framework-dependent

```bash id="ooei7j"
dotnet publish src/Cli -c Release -r win-x64 --self-contained false
```

### Self-contained

```bash id="zkjx8z"
dotnet publish src/Cli -c Release -r win-x64 --self-contained true
```

### Single-File

```bash id="u6clpb"
dotnet publish src/Cli -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

### Trimmed Single-File

```bash id="w1yg9n"
dotnet publish src/Cli -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:PublishTrimmed=true
```

---

## 6. Multi-targeting та умовна компіляція

Бібліотеку `src/Core` налаштовано на збірку під дві версії платформи:

```xml id="8tayzv"
<TargetFrameworks>net8.0;net10.0</TargetFrameworks>
```

Після виконання:

```bash id="pd4aq2"
dotnet build
```

формуються окремі збірки:

```text id="894ygf"
src/Core/bin/Debug/net8.0/Core.dll
src/Core/bin/Debug/net10.0/Core.dll
```

У коді використовується умовна компіляція:

```csharp id="fknku3"
#if NET10_0_OR_GREATER
    private const string CurrentBuildNote = "Збірка під net10.0";
#else
    private const string CurrentBuildNote = "Збірка під net8.0";
#endif
```

Це дозволяє компілювати бібліотеку `Core` під декілька версій .NET без дублювання проєкту.

## Лабораторна №4 — Доменна модель складу

У `Core.Domain` створено доменні сутності `Product`, `StockBatch`, `Movement` із
приватними конструкторами, фабриками та захищеним станом. DTO з лабораторної №3
збережено: `Product.ToDto()` і `Product.FromDto()` підтримують також поле `Note`.

### Інваріанти

- Id, SKU, назва товару й одиниця вимірювання не можуть бути порожніми (`ArgumentException`).
- Початкова кількість не може бути від'ємною (`ArgumentOutOfRangeException`).
- Прихід і видача мають бути додатними (`ArgumentOutOfRangeException`).
- Не можна видати більше, ніж є на складі або в партії (`InvalidOperationException`).
- Партія повинна належати обраному товару (`InvalidOperationException`).
- `Movement` дозволяє лише переходи Draft → Confirmed або Draft → Cancelled (`InvalidOperationException`).

### Додаткові завдання

1. `ProductDomainImporter.Convert` обробляє `ImportResult<ProductDto>` і повертає
   `ImportResult<Product>` з успішними сутностями та помилками.
2. `WarehouseStockService.IssueFromBatch` перевіряє зв'язок і залишки двох сутностей.
3. `MovementStatus` та `Movement.ChangeStatus` реалізують переходи через `switch expression`.

### Запуск

```powershell
dotnet build
dotnet run --project src/Cli -- --lab04
```

Демонстрація містить успішний сценарій, порушення інваріантів і всі три додаткові завдання.

## Лабораторна №5 — Сервісний шар та ручний DI

Реалізовано інтерфейс ICatalogStore та дві реалізації сховища:

- InMemoryCatalogStore — зберігання в оперативній пам'яті.
- FileCatalogStore — зберігання в JSON-файлі.

CatalogService реалізує додавання товару, надходження, видачу, пошук і перегляд каталогу.

Залежності передаються через конструктор. Вибір сховища здійснюється в Program.cs без DI-контейнера.

### Команди запуску

dotnet build

dotnet run --project src/Cli -- --lab05

dotnet run --project src/Cli -- --lab05 --file

Перевірено роботу двох сховищ, збереження даних у JSON і обробку помилок.

### Додаткові завдання лабораторної №5

1. `CachingCatalogStore` — декоратор над `ICatalogStore`, який кешує `List()` та `GetById()` і скидає кеш після `Add`, `Update`, `Remove`.
2. `CatalogService.Search(Func<Product, bool>)` — фільтрація товарів за довільним предикатом.
3. `StoreFactory.Create(args)` — альтернативне створення файлового або оперативного сховища за прапорцем `--file`. Основна точка композиції лишається в `Program.cs`.

Команди перевірки:

```powershell
dotnet run --project src/Cli -- --lab05 --extras
dotnet run --project src/Cli -- --lab05 --extras --cache
dotnet run --project src/Cli -- --lab05 --extras --cache --factory
dotnet run --project src/Cli -- --lab05 --extras --cache --factory --file
```

## Лабораторна №6 — Події, Action/Func та лямбди

`CatalogService.Changed` має тип `EventHandler<CatalogChangedEventArgs>`.
Дані події: `Id`, `Kind`, `Delta`, `QuantityAfter`, `At`.
`Added`, `Received`, `Issued`, `Removed` виникають лише після успішного запису
у сховище. Для `Removed` дельта дорівнює мінус останній залишок, а залишок після
видалення — 0. Повторне видалення повертає `false` і не породжує події.
`FindAll(Func<Product, bool>)` повертає матеріалізований результат пошуку;
`Search` із лабораторної №5 збережено як сумісний метод.

Точка композиції залишається у `Program.cs`, демонстрація винесена у `Lab06Demo.cs`.
Перший підписник — локальний метод, який пише в консоль та файл; другий —
збережена лямбда із замиканням над лічильником. Демо показує порядок викликів,
відписку одного, потім обох підписників, відмови інваріантів і видалення.
Core не виводить повідомлень у консоль і не пише журналів.

```powershell
dotnet build
dotnet run --project src/Cli -- --lab06
dotnet run --project src/Cli -- --lab06 --extras
dotnet run --project src/Cli -- --lab06 --extras --file --cache --factory
```

Додаткові завдання:

1. `INotificationSink` у Core та `ConsoleSink` / `FileSink` у Cli.
   У додатковому демо Cli передає кожну реалізацію в конструктор сервісу;
   підписки на `Changed` у цьому окремому сценарії відсутні.
2. `ProductCsvImporter.Load(path, Action<string>? onSkipped = null)` викликає
   делегат один раз для кожного пропущеного некоректного рядка. Збережено
   колекцію `Errors` та можливість виклику без делегата.

Журнали створюються відносно `AppContext.BaseDirectory`:
`src/Cli/bin/Debug/net10.0/logs/app.log` і `logs/sink.log` при Debug-запуску.
Кожен запуск дописує 5 рядків основного демо, а `--extras` — ще 2 рядки
в окремий `sink.log`. Каталоги створює код; файли журналів і результати
збірки виключені з Git. Приклад журналу можна отримати після запуску демо.
Помилки доступу до файла обробляє `FileSink`, щоб вони не перервали
наступного підписника. Довільний сторонній обробник, який кидає виняток,
може перервати синхронний виклик події; виконана зміна даних не скасовується.

### Перевірка

Збірка проходить без помилок і попереджень. Перевірено основний сценарій,
обидва додаткові завдання, файлове сховище, кеш і фабрику, а також запуск
попередніх лабораторних. Команди для повторення наведені вище.

Логіка сповіщень Cli зібрана у NotificationSinks.cs.

## Лабораторна №7 — звіти через LINQ to Objects

`ReportService` у Core приймає `IEnumerable<Product>` і повертає DTO, тому
логіка звітів не залежить від сховища та способу виведення. У Cli доступні
чотири підкоманди:

```powershell
dotnet run --project src/Cli -- report-top
dotnet run --project src/Cli -- report-low
dotnet run --project src/Cli -- report-groups
dotnet run --project src/Cli -- report-sum
dotnet run --project src/Cli -- --lab07 --demo
dotnet run --project src/Cli -- --lab07 --extras
```

`--lab07` без назви звіту запускає `report-top`; `--file`, `--cache` та
`--factory` з попередніх робіт залишаються доступними. За порожнього каталогу
списки показують «Немає записів», а підсумки повертають чотири нулі.
`SampleData` має 19 товарів, чотири одиниці виміру та три товари із
залишком менше 10. Топ-5 сортується за кількістю та унікальним Id, тому
повторні запуски дають той самий порядок. За базовими даними сума становить
752, середнє — 39,58, найбільший залишок — 90.

### Запити та відкладене виконання

| Метод | Питання | Оператори |
| --- | --- | --- |
| `LowStock` | Яких товарів менше порога? | `Where`, `OrderBy`, `ThenBy`, `Select`, `ToList` |
| `TopByQuantity` | Які N товарів мають найбільший залишок? | `TopBy`, `OrderByDescending`, `ThenBy`, `Take`, `Select` |
| `ByUnit` | Скільки позицій і одиниць у кожній групі? | `GroupBy`, `Count`, `Sum`, `OrderByDescending` |
| `Totals` | Які загальна, середня і максимальна кількості? | `ToList`, `Sum`, `Average`, `Max` |

Методне групування:

```csharp
source.GroupBy(p => p.Unit, StringComparer.OrdinalIgnoreCase)
    .Select(g => new GroupSummary(g.Key, g.Count(), g.Sum(p => p.Quantity)))
    .OrderByDescending(g => g.TotalQuantity)
    .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
    .ToList();
```

У демо джерелом є локальний список із `service.All().ToList()`, бо `All()`
повертає новий знімок. Побудова `source.Where(...)` ще не виконує запит:
перший `Count()` бачить 3 дефіцитні позиції, після `source.Add(...)` другий
`Count()` бачить 4. `ToList()` створює знімок; після `source.Clear()` у ньому
залишаються 4 записи. `Where` і `Select` працюють відкладено; `Count`, `Sum`
та `ToList` запускають перебір. `OrderBy` і `GroupBy` під час перебору
буферизують елементи, тому повторне виконання може бути дорогим.

### Додаткові завдання

1. `TopMovements` робить `Join` товарів і переміщень за `Product.Id` /
   `Movement.ProductId` та повертає DTO `MovementLine`.
2. Узагальнений метод-розширення `TopBy<T>` із другим ключем використано
   у двох звітах: `TopByQuantity` та `TopMovements`.
3. `ByUnitQuery` задає групування у синтаксисі `from/group/into/let/orderby/select`.
   Методний синтаксис компактніший для ланцюжка фільтрів і сортування;
   синтаксис запиту виразніше показує групу та її агрегат. На поточних
   даних обидва способи повертають однакові підсумки. Методна версія
   групує з `OrdinalIgnoreCase`, а версія запиту нормалізує ключ до нижнього
   регістру перед групуванням.
4. `--extras` вимірює `Stopwatch` на 100 000 згенерованих товарів: запит
   `Where().TopBy()` порівнюється з `Where().ToList().TopBy()`. Перед
   вимірюванням перевіряється тотожність результатів, виконується прогрів,
   а друкується медіана п'яти запусків. Проміжний список потребує
   додаткової пам'яті; час залежить від комп'ютера і стану процесу.

Звіт лабораторної №7 зберігається окремо від репозиторію.

## Лабораторна №8 — асинхронний імпорт, скасування та тести

`JsonCatalogImporter` асинхронно читає масив товарів із JSON. Пакетний режим
перевіряє весь файл перед додаванням. Потоковий режим читає записи через
`IAsyncEnumerable<Product>` і передає їх у сервіс по одному. Обидва режими
пропускають наявні Id та викликають `Changed` після кожного успішного додавання.
Скасування зупиняє подальшу обробку. Уже додані записи лишаються в поточному
сховищі, тому повторний імпорт може їх пропустити. Демонстраційний CLI
використовує окреме сховище в пам’яті на кожен запуск.

```powershell
dotnet run --project src/Cli -- --file
dotnet run --project src/Cli -- --lab08 data/sample.json --progress
dotnet run --project src/Cli -- --lab08 data/sample.json --stream --progress
dotnet run --project src/Cli -- --lab08 --timeout-ms=0
```

Перші три команди імпортують по п’ять записів. `--progress` показує відсоток
оброблених записів під час додавання в пакетному режимі, а в потоковому
режимі показує їх кількість, бо загальний розмір масиву ще невідомий.
`--timeout-ms=0` одразу подає сигнал таймауту. Щоб перевірити скасування
під час роботи, запустіть імпорт великого JSON із `--timeout-ms=50` або
натисніть Ctrl+C. Очікуване повідомлення — «Імпорт скасовано.»

Для перевірки доменної помилки скопіюйте `data/sample.json`, змініть
`quantity` другого товару на `0` і передайте шлях до копії після `--lab08`.
CLI покаже «Дані відхилено» з номером запису. Пошкоджений синтаксис JSON
і помилки файлової системи мають окремі повідомлення.

```powershell
dotnet test
dotnet test --collect:"XPlat Code Coverage"
```

`Core.Tests` посилається на `Core`. Тести використовують власні набори даних
і сховище в пам’яті, а перевірка помилки JSON-запису створює один тимчасовий
файл і видаляє його в `finally`. Coverlet зберігає `coverage.cobertura.xml`
в `tests/Core.Tests/TestResults`.

## Лабораторна №9 — шляхи, JSON, конфігурація та User Secrets

Варіант «Склад». Пакети конфігурації підключено до `Cli`. У `Core` описано
`AppOptions` і оновлено наявний `FileCatalogStore`. Методи `ICatalogStore`
синхронні. Режим `--lab08` виконує асинхронний імпорт у пам’ять.

### Запуск і демонстрація

```powershell
dotnet build
dotnet test
dotnet run --project src/Cli -- --lab09
dotnet run --project src/Cli -- import data/sample.json
dotnet run --project src/Cli -- export
dotnet run --project src/Cli -- export data/backup.json
```

`--lab09` показує профіль, шлях і статус ключа. `import <файл.json>` перевіряє
весь масив і замінює каталог за один запис. Некоректний JSON, порушення
інваріантів або повторний Id залишають попередній каталог цілим. `export`
записує каталог у налаштований файл. `export <файл.json>` створює окрему
копію. Порожній каталог експортується як `[]`. Явно передані шляхи до файлів
імпорту та експорту відраховуються від поточного каталогу.

JSON містить `id`, `sku`, `name`, `unit`, `quantity` і необов’язкове
`note`. Кирилицю видно безпосередньо у файлі. Імпорт підтримує залишок `0`
і старі імена полів у PascalCase. Сховище пише дані до сусіднього файла
`*.tmp`, а потім замінює цільовий файл через `File.Move`. Демонстрації №5–7
використовують свій файл `data/catalog.json`.

### Профілі та ключі

За замовчуванням `Development` використовує рівень `Debug` і файл
`data/items.json`. Профіль `Production` використовує рівень `Information`
і файл `data/production/items.json`. Обидва шляхи відраховуються від
`AppContext.BaseDirectory`.

| Ключ | Дія | Змінна середовища |
| --- | --- | --- |
| `EnvironmentName` | Назва профілю у виводі | `CROSSAPP_EnvironmentName` |
| `Storage:DataPath` | Каталог зберігання | `CROSSAPP_Storage__DataPath` |
| `Storage:FileName` | Ім’я файлу каталогу | `CROSSAPP_Storage__FileName` |
| `Logging:MinimumLevel` | Мінімальний рівень журналу | `CROSSAPP_Logging__MinimumLevel` |
| `Warehouse:DefaultUnit` | Одиниця, якщо у вхідному JSON пропущено `unit` | `CROSSAPP_Warehouse__DefaultUnit` |
| `Integration:ApiKey` | Навчальний ключ. CLI показує лише наявність | `CROSSAPP_Integration__ApiKey` |

Пріоритет зростає в такому порядку: `appsettings.json` → файл вибраного
профілю → User Secrets → змінні з префіксом `CROSSAPP_` → аргументи
`--Ключ=значення`. Непорожня `CROSSAPP_DATA_PATH` окремо перекриває
`Storage:DataPath` з усіх джерел. Змінна `CROSSAPP_ENVIRONMENT` вибирає
файл профілю.

**PowerShell**

```powershell
$env:CROSSAPP_ENVIRONMENT = "Production"
$env:CROSSAPP_Storage__DataPath = "data/demo"
dotnet run --project src/Cli -- --lab09 --Storage:FileName=stock.json
Remove-Item Env:CROSSAPP_ENVIRONMENT, Env:CROSSAPP_Storage__DataPath

$env:CROSSAPP_DATA_PATH = Join-Path $env:TEMP "crossapp-lab09"
dotnet run --project src/Cli -- import data/sample.json
dotnet run --project src/Cli -- export
Get-Content -LiteralPath (Join-Path $env:CROSSAPP_DATA_PATH "items.json") -Encoding UTF8
Remove-Item Env:CROSSAPP_DATA_PATH
```

**Bash**

```bash
CROSSAPP_ENVIRONMENT=Production CROSSAPP_Storage__DataPath=data/demo \
  dotnet run --project src/Cli -- --lab09 --Storage:FileName=stock.json
CROSSAPP_DATA_PATH=/tmp/crossapp-lab09 dotnet run --project src/Cli -- import data/sample.json
CROSSAPP_DATA_PATH=/tmp/crossapp-lab09 dotnet run --project src/Cli -- export
```

Ідентифікатор User Secrets заданий у `src/Cli/Cli.csproj`. Для захисту
можна додати умовний ключ командою
`dotnet user-secrets set "Integration:ApiKey" "demo-only" --project src/Cli`.
У Windows значення зберігається в
`%APPDATA%/Microsoft/UserSecrets/<UserSecretsId>/secrets.json`, у Linux і
macOS — у `~/.microsoft/usersecrets/<UserSecretsId>/secrets.json`. Для
перевірки змінної середовища задайте
`$env:CROSSAPP_Integration__ApiKey = "demo-env"` у PowerShell або виконайте
`CROSSAPP_Integration__ApiKey=demo-env dotnet run --project src/Cli -- --lab09`
у Bash. CLI показує `ApiKey: присутній`.

### Звіт і результати перевірки

`Path.Combine(DataPath, FileName)` підставляє роздільник поточної ОС.
`Path.GetFullPath` прив’язує відносний шлях до каталогу застосунку.
Запуск з кореня рішення та із `src/Cli` показав однаковий шлях. Нижче
результати Debug-збірки зі скороченими шляхами.

```text
Development, Debug:       <каталог застосунку>/data/items.json
Production, Information:  <каталог застосунку>/data/production/items.json
З CROSSAPP_DATA_PATH:     <вказаний тимчасовий каталог>/items.json
Імпортовано 5 записів.
Експортовано 5 записів.
```

Перевірено імпорт раніше експортованого файла, створення відсутнього
каталогу, читабельну кирилицю, нульовий залишок і збереження даних після
відхиленого імпорту. Після невдалого запису тимчасовий файл прибирається.
Окремо перевірено User Secrets і змінну середовища.

## Лабораторна №10 — Minimal API для складу

### Запуск і перевірка

```powershell
dotnet build CrossApp.slnx
dotnet test CrossApp.slnx
dotnet run --project src/Api --launch-profile Api
```

Профіль `Api` задає порт `5080` і середовище `Development`.
У цьому середовищі доступні [Scalar](http://localhost:5080/scalar/v1)
та [OpenAPI](http://localhost:5080/openapi/v1.json).
Готові запити для демонстрації CRUD є у [Api.http](src/Api/Api.http).

### Маршрути

| Метод | Шлях | Тіло запиту | Коди відповіді |
| --- | --- | --- | --- |
| GET | `/api/products` | — | `200`, `400`, `500` |
| GET | `/api/products/{id}` | — | `200`, `404`, `500` |
| POST | `/api/products` | `SaveProductRequest` | `201` з `Location`, `400`, `409`, `415`, `500` |
| PUT | `/api/products/{id}` | `SaveProductRequest` | `200`, `400`, `404`, `409`, `415`, `500` |
| DELETE | `/api/products/{id}` | — | `204`, `404`, `500` |
| GET | `/api/products/low-stock?threshold=5` | — | `200`, `400`, `500` |
| GET | `/health` | — | `200` |

`GET /api/products` повертає масив товарів. Параметри `page`, `pageSize` або
`search` вмикають формат `{ "items": [...], "total": N }`. Нумерація сторінок
починається з 1, розмір сторінки за замовчуванням становить 20 і може бути від 1
до 100. Пошук охоплює назву й артикул без урахування регістру. У `total` входять
усі товари, які відповідають пошуку. Маршрут низьких залишків повертає товари
з кількістю, меншою за `threshold` (типове значення 5).

`SaveProductRequest` містить поля `sku`, `name`, `unit` і `quantity`, які
клієнт надсилає під час створення або оновлення. Вихідний `ProductDto` додає
`id` і фіксує JSON-контракт незалежно від змін у доменній моделі. Валідацію
виконує FluentValidation через `AddEndpointFilter`. Межі для артикула,
назви й одиниці вимірювання становлять 50, 200 і 20 символів відповідно.
Кількість задається цілим невід’ємним числом.

### Приклади curl у PowerShell

```powershell
$apiUrl = 'http://localhost:5080'
$OutputEncoding = [System.Text.UTF8Encoding]::new($false)

'{"sku":"A-100","name":"Цемент М400","unit":"мішок","quantity":40}' |
  curl.exe -i "$apiUrl/api/products" -H 'Content-Type: application/json' --data-binary '@-'

'{"sku":"","name":"X","unit":"","quantity":-1}' |
  curl.exe -i "$apiUrl/api/products" -H 'Content-Type: application/json' --data-binary '@-'

curl.exe -i "$apiUrl/api/products?page=1&pageSize=20&search=A-100"
curl.exe -i "$apiUrl/api/products/low-stock?threshold=5"
```

### Результати перевірки

Витяг із виводу `curl` після успішного та відхиленого `POST`.

```http
HTTP/1.1 201 Created
Content-Type: application/json; charset=utf-8
Location: http://localhost:5080/api/products/1bbf22b956754da088d626a44b9d97b5

{"id":"1bbf22b956754da088d626a44b9d97b5","sku":"A-100","name":"Цемент М400","unit":"мішок","quantity":40}

HTTP/1.1 400 Bad Request
Content-Type: application/problem+json

{"title":"One or more validation errors occurred.","status":400,"errors":{"Sku":["Артикул обов'язковий."],"Unit":["Одиниця виміру обов'язкова."],"Quantity":["Кількість не може бути від'ємною."]}}
```

Запит за `Location` повернув `200`. Оновлення повернуло `200`, видалення —
`204`, а наступний `GET` за тим самим ідентифікатором — `404`.
Рішення зібралося без попереджень і помилок, пройшли всі 26 тестів.

![Scalar із маршрутами CRUD та низьких залишків](reports/lab10/scalar.png)

### DI та обробка помилок

`InMemoryCatalogStore` зареєстровано як Singleton, тому всі HTTP-запити
працюють із одним каталогом до перезапуску API. Блокування в сховищі захищає
колекцію за одночасного доступу, а заміна товару перевіряє його наявність
під тим самим блокуванням. Обробники отримують `IAsyncCatalogStore` через DI
і передають `CancellationToken` запиту. Scoped-сервіс мав би один екземпляр
на запит, а Transient створювався б під час кожного отримання з DI.

Помилки полів повертаються як `400 ValidationProblemDetails`.
Окремий обробник перетворює `DomainException` на `409 Conflict`.
`AddProblemDetails` і `UseExceptionHandler` формують відповідь для
неочікуваних серверних помилок і приховують внутрішні деталі.
У `tests/Api.Tests` інтеграційні тести через `WebApplicationFactory`
перевіряють CRUD, валідацію, пагінацію, обробку помилок і доступність документації.

Довідка щодо інтеграції [ASP.NET Core OpenAPI](https://learn.microsoft.com/aspnet/core/fundamentals/minimal-apis/openapi?view=aspnetcore-10.0),
[Scalar](https://scalar.com/docs-for/dotnet) і [FluentValidation](https://docs.fluentvalidation.net/en/latest/async.html).

## Лабораторна №11 — EF Core та SQLite

API зберігає товари у `data/app.db`. Проєкт `Infrastructure` містить
`AppDbContext`, моделі таблиць, міграцію `InitialCreate` та `EfCatalogStore`.
Контекст і сховище мають життєвий цикл Scoped. Сховище реалізує
`ICatalogStore` для синхронних клієнтів та `IAsyncCatalogStore` для API.
Обробники передають токен скасування до методів EF Core. Доменний `Product`
відновлюється через `Product.Create`. Пакети EF Core підключені в
`Infrastructure` і в точці входу `Api`.

`Products` має унікальний індекс за `Sku`. Повторний артикул у `POST` або
`PUT` повертає `409 Conflict`. `Batches.ProductId` посилається на
`Products.Id` з каскадним видаленням. `Products.Quantity` містить поточний
залишок, а `Batches` призначена для записів надходжень. Звичайні операції
створення й оновлення товару записують лише товар.

### Міграції та запуск

Команди з кореня репозиторію після встановлення .NET 10 SDK.

```powershell
dotnet tool install --global dotnet-ef --version 10.0.12
dotnet ef database update --project src/Infrastructure --startup-project src/Api
dotnet ef migrations list --project src/Infrastructure --startup-project src/Api
dotnet build CrossApp.slnx
dotnet test CrossApp.slnx
dotnet run --project src/Api --launch-profile Api
```

Початкова міграція вже є у `src/Infrastructure/Migrations`. Для майбутньої
зміни моделі створіть нову міграцію командою
`dotnet ef migrations add НазваЗміни --project src/Infrastructure --startup-project src/Api`.
У Development API застосовує міграції під час запуску. У Production
застосуйте їх командою `database update` перед запуском API.

Ключ `ConnectionStrings:AppDb` задається в `src/Api/appsettings.json`.
Стандартне значення `Data Source=../../data/app.db` обчислюється від
`ContentRootPath` проєкту API. Каталог створюється автоматично. За потреби
перевизначте рядок підключення через `ConnectionStrings__AppDb`, наприклад
`Data Source=D:/warehouse/app.db` у Windows. Використовуйте той самий
рядок підключення для міграцій і запуску API.

### Перевірка збереження даних

Запустіть API та надішліть запит з іншого термінала PowerShell.

```powershell
$apiUrl = 'http://localhost:5080'
Invoke-WebRequest "$apiUrl/api/products" -Method Post -ContentType 'application/json' `
  -Body '{"sku":"LAB11-01","name":"Цемент М400","unit":"мішок","quantity":40}'
```

Перший запит повертає `201 Created`. Зупиніть API через Ctrl+C, запустіть
його знову й виконайте `Invoke-RestMethod "$apiUrl/api/products"`.
Список міститиме товар із тим самим ідентифікатором. Повторний `POST`
з тим самим артикулом повертає `409 Conflict`.

Для огляду структури БД виконайте `sqlite3 data/app.db ".tables"`.
SQLite покаже `Products`, `Batches` і таблицю історії `__EFMigrationsHistory`.

### Скидання локальної БД

Зупиніть API. Перша команда безповоротно видалить дані з налаштованої БД.
Друга відтворить порожню схему з міграцій.

```powershell
dotnet ef database drop --force --project src/Infrastructure --startup-project src/Api
dotnet ef database update --project src/Infrastructure --startup-project src/Api
```

Міграції та знімок моделі зберігаються в репозиторії. Файл SQLite і
супровідні файли `*.db-shm` та `*.db-wal` ігноруються Git.

## Лабораторна №12 — Blazor-клієнт складу

З кореня рішення запустіть у першому терміналі API (5080), у другому Web (5090).

```powershell
dotnet run --project src/Api --launch-profile Api
```

```powershell
dotnet run --project src/Web --launch-profile http
```

Відкрийте [товари](http://localhost:5090/products) та [Scalar](http://localhost:5080/scalar).
У Development API застосовує міграції до SQLite під час запуску.
Для демонстрації з порожньою базою перед запуском API в першому терміналі виконайте
`$env:ConnectionStrings__AppDb = "Data Source=$PWD/data/demo-$([guid]::NewGuid()).db"`.
Для перевірки збереження перезапустіть API в тому самому терміналі без повторного присвоєння.

- У `src/Web/appsettings.json` параметр `Api:BaseUrl` задає адресу API `http://localhost:5080` для AddHttpClient.
- У `src/Api/appsettings.json` ключ `Cors:WebOrigin` дозволяє джерело `http://localhost:5090`. UseCors викликається до MapProducts.
- Режим Interactive Server задано для Routes. C# виконується на сервері Web, SignalR передає події й оновлення інтерфейсу. Серверні запити HttpClient не потребують CORS. Для WebAssembly з іншого порту браузер перевіряв би дозвіл CORS. Scalar та API мають спільне джерело.
- Web посилається лише на Contracts. Спільні DTO зменшують дублювання, але вимагають узгодження версій при зміні контракту.
- API виконує пошук за назвою чи артикулом і сортування до пагінації. Приклад запиту — `GET /api/products?search=цемент&sort=-quantity&page=1&pageSize=10`. Значення sort — name, sku, quantity, -quantity. Без page, pageSize і search зберігається формат масиву.
- Після підтвердження DELETE клієнт оновлює список без перезавантаження. При виході зі сторінки CancellationTokenSource скасовує запит.
- Для перевірки 400 заповніть форму з артикулом довшим за 50 символів. Повторний артикул дає 409, [відсутній товар](http://localhost:5090/products/missing) — 404. Зупиніть API та оновіть список для перевірки мережевої помилки.

![Список товарів після створення](reports/lab12/list.png)

[Серверна помилка валідації](reports/lab12/error.png)
