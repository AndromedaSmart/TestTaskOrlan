# Image Processor CLI

Кроссплатформенное CLI-приложение на .NET 8, выполняющее предобработку JPG-кадров: перевод в оттенки серого и изменение размера до 640×640 с параллельной обработкой файлов.

## Требования

- .NET SDK 8.0+ (в проекте включена локальная установка в `dotnet8/`)
- Emgu.CV пакеты подтягиваются автоматически через `dotnet restore`
- **macOS ARM64**: автоматически используется `Emgu.CV.runtime.mini.macos`
- **Linux**: автоматически используется `Emgu.CV.runtime.ubuntu`

## Структура проекта

```
TestTaskOrlan/
├── Program.cs                 # Основной код приложения
├── TestTaskOrlan.csproj       # Файл проекта .NET
├── dotnet8/                   # Локальная установка .NET 8.0
├── data/
│   ├── raw/                   # Входная директория с исходными изображениями
│   └── processed/             # Выходная директория с обработанными изображениями
│       └── processing_results.json  # JSON файл с результатами обработки
└── README.md                  # Этот файл
```

## Сборка и запуск

Проект автоматически определяет платформу и использует соответствующие runtime пакеты:
- **Windows**: `Emgu.CV.runtime.windows` (версия 4.12.0.5764)
- **macOS**: `Emgu.CV.runtime.mini.macos` (версия 4.12.0.5764)
- **Linux**: `Emgu.CV.runtime.ubuntu` (версия 4.4.0.4099)

### Локальный запуск

#### Windows

Приложение автоматически использует `Emgu.CV.runtime.windows` при сборке на Windows:

```cmd
# Восстановление зависимостей
dotnet restore

# Запуск приложения
dotnet run -- --input "C:\data\raw" --output "C:\data\processed"
```

Или с использованием PowerShell:

```powershell
dotnet run -- --input "C:\data\raw" --output "C:\data\processed"
```

#### macOS

Проект использует локальную установку .NET 8.0 из директории `dotnet8/`:

```bash
# Восстановление зависимостей
./dotnet8/dotnet restore

# Запуск приложения
./dotnet8/dotnet run -- --input "./data/raw" --output "./data/processed"
```

#### Linux

На Linux проект работает напрямую:

```bash
# Восстановление зависимостей
dotnet restore

# Запуск приложения
dotnet run -- --input "./data/raw" --output "./data/processed"
```

> Обратить внимание на `--` перед параметрами приложения, если запускать через `dotnet run`.

## Поведение

- Принимаются только файлы с расширениями `.jpg` и `.jpeg` из указанной входной директории.
- Каждое изображение обрабатывается в отдельном потоке (ограничение по количеству ядер машины).
- В консоль выводится прогресс (`Processed X/Y`), ошибки чтения/записи и финальная статистика.
- **Обработка битых файлов**: Коррептые файлы обрабатываются с ошибкой, но не останавливают обработку остальных.
- **Потокобезопасность**: Используются `Interlocked` для атомарных операций и `lock` для синхронизации вывода.
- **Освобождение ресурсов**: Все графические объекты (`Image<Bgr, byte>`, `Image<Gray, byte>`) освобождаются через `Dispose` в `finally` блоках.
- Для каждого кадра:
  1. Проверка доступности файла и прав доступа.
  2. Загрузка оригинала с диска с обработкой ошибок декодирования.
  3. Конвертация в оттенки серого с валидацией результата.
  4. Масштабирование до 640×640 с проверкой размеров.
  5. Сохранение результата в директорию `--output` с тем же именем файла.

## Результаты обработки

После завершения обработки в выходной директории автоматически создается файл `processing_results.json` со следующей информацией:

```json
{
  "Timestamp": "2025-11-26 17:19:29",
  "InputDirectory": "/path/to/input",
  "OutputDirectory": "/path/to/output",
  "TotalImages": 5,
  "Processed": 5,
  "Failures": 0,
  "SuccessRate": 100,
  "ElapsedTime": "00:00:00.071",
  "ElapsedMilliseconds": 71.0895,
  "AverageTimePerFrame": "00:00:00.014",
  "AverageTimePerFrameMs": 14.2179
}
```

## Примеры использования

### macOS

```bash
./dotnet8/dotnet run -- --input "/path/to/raw/images" --output "/path/to/processed"
```

### Linux

```bash
dotnet run -- --input "/path/to/raw/images" --output "/path/to/processed"
```

### Windows

Приложение автоматически использует `Emgu.CV.runtime.windows` при сборке на Windows.

```cmd
dotnet run -- --input "C:\data\raw" --output "C:\data\processed"
```

Или с использованием PowerShell:

```powershell
dotnet run -- --input "C:\data\raw" --output "C:\data\processed"
```

## Используемые технологии

- **.NET 8.0** - платформа выполнения
- **Emgu.CV 4.12.0** - .NET обертка для OpenCV
- **System.CommandLine** - обработка аргументов командной строки
- **System.Text.Json** - сериализация результатов в JSON

## Установка .NET SDK

Если .NET 8.0 не установлен, проект включает скрипт `dotnet-install.sh` для установки локальной версии в директорию `dotnet8/`.

## Лицензия

Проект использует библиотеку Emgu.CV, которая может требовать коммерческую лицензию для некоторых сценариев использования. Подробности см. на [официальном сайте Emgu CV](https://www.emgu.com/).
