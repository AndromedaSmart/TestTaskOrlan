# Image Processor CLI

Кроссплатформенное CLI-приложение на .NET 8, выполняющее предобработку JPG-кадров: перевод в оттенки серого и изменение размера до 640×640 с параллельной обработкой файлов.

## Требования

- .NET SDK 8.0+ (в проекте включена локальная установка в `dotnet8/`)
- Emgu.CV пакеты подтягиваются автоматически через `dotnet restore`
- **macOS ARM64**: автоматически используется `Emgu.CV.runtime.mini.macos`
- **Linux**: автоматически используется `Emgu.CV.runtime.ubuntu` (без необходимости Docker)
- Для Linux также доступен вариант через Docker (см. [DOCKER.md](DOCKER.md))

## Структура проекта

```
TestTaskOrlan/
├── Program.cs                 # Основной код приложения
├── TestTaskOrlan.csproj       # Файл проекта .NET
├── dotnet8/                   # Локальная установка .NET 8.0
├── Dockerfile                 # Docker образ для Linux
├── docker-run.sh              # Скрипт для запуска в Docker
├── DOCKER.md                  # Инструкции по использованию Docker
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

На Linux проект работает напрямую без Docker:

```bash
# Восстановление зависимостей
dotnet restore

# Запуск приложения
dotnet run -- --input "./data/raw" --output "./data/processed"
```

> Обратите внимание на `--` перед параметрами приложения, если запускаете через `dotnet run`.

### Запуск через Docker (опционально)

Для запуска в Docker контейнере см. подробные инструкции в [DOCKER.md](DOCKER.md):

```bash
# Сборка образа
docker build -t testtaskorlan:latest .

# Запуск через скрипт
./docker-run.sh ./data/raw ./data/processed
```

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

### Docker (опционально)

```bash
docker run --rm \
  -v "$(pwd)/data/raw:/input:ro" \
  -v "$(pwd)/data/processed:/output" \
  testtaskorlan:latest \
  --input "/input" \
  --output "/output"
```

## Используемые технологии

- **.NET 8.0** - платформа выполнения
- **Emgu.CV 4.12.0** - .NET обертка для OpenCV
- **System.CommandLine** - обработка аргументов командной строки
- **System.Text.Json** - сериализация результатов в JSON

## Особенности

- ✅ **Кроссплатформенность**: Работает на Windows, macOS и Linux без пересборки или правок кода
- ✅ **Windows**: Полная поддержка через `Emgu.CV.runtime.windows`
- ✅ **macOS ARM64 (M1/M2)**: Полная поддержка нативных библиотек
- ✅ **WSL/Linux**: Работает в WSL и Linux без пересборки или правок кода
- ✅ **Автоматический выбор runtime**: Пакеты выбираются автоматически в зависимости от платформы
- ✅ **Параллельная обработка**: Корректное использование `Parallel.ForEach` с `Interlocked` и `lock` для синхронизации
- ✅ **Управление ресурсами**: Полное освобождение памяти через `using` и `Dispose` в `finally` блоках
- ✅ **Обработка исключений**: Детальная обработка битых файлов, ошибок доступа, I/O ошибок
- ✅ **Структурированный код**: Разделение на логические методы с XML-документацией
- ✅ **Автоматическое сохранение статистики**: JSON файл с детальной информацией, включая сообщения об ошибках
- ✅ **Кроссплатформенность**: macOS, Linux (включая WSL), Windows

## Установка .NET SDK

Если .NET 8.0 не установлен, проект включает скрипт `dotnet-install.sh` для установки локальной версии в директорию `dotnet8/`.

## Лицензия

Проект использует библиотеку Emgu.CV, которая может требовать коммерческую лицензию для некоторых сценариев использования. Подробности см. на [официальном сайте Emgu CV](https://www.emgu.com/).
