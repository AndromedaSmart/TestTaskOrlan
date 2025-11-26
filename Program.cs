using System.Collections.Concurrent;
using System.CommandLine;
using System.Diagnostics;
using System.Threading;
using Emgu.CV;
using Emgu.CV.CvEnum;
using Emgu.CV.Structure;

var inputOption = new Option<DirectoryInfo>(
    aliases: new[] { "--input", "-i" },
    description: "Путь к директории с исходными JPG изображениями")
{
    IsRequired = true
};
inputOption.AddValidator(result =>
{
    var dir = result.GetValueForOption(inputOption);
    if (dir != null && !dir.Exists)
    {
        result.ErrorMessage = $"Входная директория '{dir.FullName}' не существует.";
    }
});

var outputOption = new Option<DirectoryInfo>(
    aliases: new[] { "--output", "-o" },
    description: "Путь к директории для сохранения обработанных изображений")
{
    IsRequired = true
};

var root = new RootCommand("Пайплайн предобработки изображений (оттенки серого + изменение размера до 640x640)")
{
    inputOption,
    outputOption
};

root.SetHandler((inputDir, outputDir) =>
{
    try
    {
        ValidateDirectories(inputDir, outputDir);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Ошибка: {ex.Message}");
        Environment.ExitCode = 1;
        return;
    }

    var images = EnumerateImages(inputDir.FullName).ToList();
    if (images.Count == 0)
    {
        Console.WriteLine("Входная директория не содержит файлов JPG/JPEG.");
        Environment.ExitCode = 1;
        return;
    }

    Console.WriteLine($"Найдено изображений для обработки: {images.Count}");
    Console.WriteLine($"Входная директория: {inputDir.FullName}");
    Console.WriteLine($"Выходная директория: {outputDir.FullName}");
    Console.WriteLine();

    try
    {
        Directory.CreateDirectory(outputDir.FullName);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Не удалось создать выходную директорию: {ex.Message}");
        Environment.ExitCode = 1;
        return;
    }

    var processingResult = ProcessImages(images, outputDir.FullName);
    PrintResults(processingResult, images.Count);
    SaveResults(processingResult, inputDir.FullName, outputDir.FullName, images.Count);
    
    Environment.ExitCode = processingResult.Errors > 0 ? 1 : 0;
}, inputOption, outputOption);

return await root.InvokeAsync(args);

static void ValidateDirectories(DirectoryInfo inputDir, DirectoryInfo outputDir)
{
    if (!inputDir.Exists)
    {
        throw new DirectoryNotFoundException($"Входная директория '{inputDir.FullName}' не найдена.");
    }

    if (inputDir.FullName.Equals(outputDir.FullName, StringComparison.OrdinalIgnoreCase))
    {
        throw new ArgumentException("Входная и выходная директории должны отличаться.");
    }
}
static IEnumerable<string> EnumerateImages(string inputPath)
{
    var supportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg" };
    var files = new List<string>();
    
    try
    {
        files.AddRange(Directory.EnumerateFiles(inputPath));
    }
    catch (UnauthorizedAccessException ex)
    {
        throw new UnauthorizedAccessException($"Доступ к директории '{inputPath}' запрещен: {ex.Message}", ex);
    }
    catch (DirectoryNotFoundException ex)
    {
        throw new DirectoryNotFoundException($"Директория не найдена: {ex.Message}", ex);
    }
    
    foreach (var file in files)
    {
        if (supportedExtensions.Contains(Path.GetExtension(file)))
        {
            yield return file;
        }
    }
}

static ProcessingResult ProcessImages(List<string> images, string outputDir)
{
    var processed = 0;
    var errors = 0;
    var sw = Stopwatch.StartNew();
    var errorMessages = new ConcurrentBag<string>();
    var locker = new object();

    Parallel.ForEach(
        images,
        new ParallelOptions 
        { 
            MaxDegreeOfParallelism = Environment.ProcessorCount 
        },
        imagePath =>
        {
            try
            {
                ProcessImage(imagePath, outputDir);
                var done = Interlocked.Increment(ref processed);
                
                if (done % 5 == 0 || done == images.Count)
                {
                    lock (locker)
                    {
                        Console.WriteLine($"Обработано {done}/{images.Count}");
                    }
                }
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref errors);
                var errorMsg = $"Не удалось обработать '{Path.GetFileName(imagePath)}': {ex.Message}";
                errorMessages.Add(errorMsg);
                
                lock (locker)
                {
                    Console.Error.WriteLine(errorMsg);
                }
            }
        });

    sw.Stop();
    return new ProcessingResult(
        processed,
        errors,
        sw.Elapsed,
        errorMessages.ToList());
}

static void ProcessImage(string inputFile, string outputDir)
{
    if (!File.Exists(inputFile))
    {
        throw new FileNotFoundException($"Файл не найден: {inputFile}");
    }

    try
    {
        using var testStream = File.OpenRead(inputFile);
    }
    catch (UnauthorizedAccessException)
    {
        throw new UnauthorizedAccessException($"Доступ к файлу запрещен: {inputFile}");
    }
    catch (IOException ex)
    {
        throw new IOException($"Не удалось прочитать файл '{inputFile}': {ex.Message}", ex);
    }

    Image<Bgr, byte>? src = null;
    Image<Gray, byte>? gray = null;
    Image<Gray, byte>? resized = null;

    try
    {
        try
        {
            src = new Image<Bgr, byte>(inputFile);
        }
        catch (Exception ex) when (ex is OutOfMemoryException || ex.Message.Contains("decode", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"Не удалось декодировать изображение '{inputFile}': Файл может быть поврежден или иметь неподдерживаемый формат.", ex);
        }

        if (src == null || src.Data == null)
        {
            throw new InvalidDataException($"Не удалось загрузить изображение '{inputFile}': Изображение равно null или недействительно.");
        }
        
        if (src.Width == 0 || src.Height == 0)
        {
            throw new InvalidDataException($"Не удалось загрузить изображение '{inputFile}': Изображение имеет нулевые размеры.");
        }

        try
        {
            gray = src.Convert<Gray, byte>();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Не удалось преобразовать изображение в оттенки серого: {ex.Message}", ex);
        }

        if (gray == null || gray.Data == null)
        {
            throw new InvalidOperationException("Преобразование в оттенки серого вернуло null изображение.");
        }
        
        if (gray.Width == 0 || gray.Height == 0)
        {
            throw new InvalidOperationException("Преобразование в оттенки серого вернуло пустое изображение.");
        }

        try
        {
            var targetSize = 640;
            var width = gray.Width;
            var height = gray.Height;
            
            var scale = Math.Min((double)targetSize / width, (double)targetSize / height);
            var newWidth = (int)(width * scale);
            var newHeight = (int)(height * scale);
            
            var scaled = gray.Resize(newWidth, newHeight, Inter.Area);
            
            resized = new Image<Gray, byte>(targetSize, targetSize);
            resized.SetValue(new Gray(0));
            
            var x = (targetSize - newWidth) / 2;
            var y = (targetSize - newHeight) / 2;
            
            var roi = new System.Drawing.Rectangle(x, y, newWidth, newHeight);
            resized.ROI = roi;
            scaled.CopyTo(resized);
            resized.ROI = System.Drawing.Rectangle.Empty;
            
            scaled.Dispose();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Не удалось изменить размер изображения: {ex.Message}", ex);
        }

        if (resized == null || resized.Data == null)
        {
            throw new InvalidOperationException("Операция изменения размера вернула null изображение.");
        }
        
        if (resized.Width == 0 || resized.Height == 0)
        {
            throw new InvalidOperationException("Операция изменения размера вернула пустое изображение.");
        }

        var destination = Path.Combine(outputDir, Path.GetFileName(inputFile));
        try
        {
            resized.Save(destination);
        }
        catch (UnauthorizedAccessException)
        {
            throw new UnauthorizedAccessException($"Доступ запрещен при сохранении в: {destination}");
        }
        catch (DirectoryNotFoundException)
        {
            throw new DirectoryNotFoundException($"Выходная директория не существует: {outputDir}");
        }
        catch (IOException ex)
        {
            throw new IOException($"Не удалось сохранить изображение в '{destination}': {ex.Message}", ex);
        }
    }
    finally
    {
        resized?.Dispose();
        gray?.Dispose();
        src?.Dispose();
    }
}

static void PrintResults(ProcessingResult result, int totalImages)
{
    var avg = TimeSpan.FromMilliseconds(result.Elapsed.TotalMilliseconds / Math.Max(result.Processed, 1));
    
    Console.WriteLine();
    Console.WriteLine($"Всего обработано: {result.Processed}/{totalImages}");
    Console.WriteLine($"Ошибок: {result.Errors}");
    Console.WriteLine($"Затрачено времени: {result.Elapsed}");
    Console.WriteLine($"Среднее время на кадр: {avg}");
}
static void SaveResults(ProcessingResult result, string inputDir, string outputDir, int totalImages)
{
    var avg = TimeSpan.FromMilliseconds(result.Elapsed.TotalMilliseconds / Math.Max(result.Processed, 1));
    var resultsFile = Path.Combine(outputDir, "processing_results.json");
    
    var results = new
    {
        Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
        InputDirectory = inputDir,
        OutputDirectory = outputDir,
        TotalImages = totalImages,
        Processed = result.Processed,
        Failures = result.Errors,
        SuccessRate = totalImages > 0 ? (double)result.Processed / totalImages * 100 : 0,
        ElapsedTime = result.Elapsed.ToString(@"hh\:mm\:ss\.fff"),
        ElapsedMilliseconds = result.Elapsed.TotalMilliseconds,
        AverageTimePerFrame = avg.ToString(@"hh\:mm\:ss\.fff"),
        AverageTimePerFrameMs = avg.TotalMilliseconds,
        ErrorMessages = result.ErrorMessages
    };

    try
    {
        var json = System.Text.Json.JsonSerializer.Serialize(results, new System.Text.Json.JsonSerializerOptions 
        { 
            WriteIndented = true 
        });
        File.WriteAllText(resultsFile, json);
        Console.WriteLine($"Результаты сохранены в: {resultsFile}");
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Предупреждение: Не удалось сохранить файл результатов: {ex.Message}");
    }
}
class ProcessingResult
{
    public int Processed { get; init; }
    public int Errors { get; init; }
    public TimeSpan Elapsed { get; init; }
    public List<string> ErrorMessages { get; init; }

    public ProcessingResult(int processed, int errors, TimeSpan elapsed, List<string> errorMessages)
    {
        Processed = processed;
        Errors = errors;
        Elapsed = elapsed;
        ErrorMessages = errorMessages;
    }
}
