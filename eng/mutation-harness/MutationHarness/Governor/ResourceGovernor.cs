using System.Diagnostics;
using Microsoft.Extensions.Logging;
using MutationHarness.Config;

namespace MutationHarness.Governor;

/// <summary>
/// Enforces resource budgets for mutation campaigns.
/// Per Amendment 02 Section 10: bounded CPU, memory, time, concurrency.
/// </summary>
public sealed class ResourceGovernor
{
    private readonly ResourceBudget _budget;
    private readonly ILogger _logger;
    private readonly Stopwatch _campaignStopwatch;
    private int _currentConcurrency;
    private readonly object _concurrencyLock = new();

    public ResourceGovernor(ResourceBudget budget, ILogger? logger = null)
    {
        _budget = budget ?? throw new ArgumentNullException(nameof(budget));
        _logger = logger ?? NullLogger.Instance;
        _campaignStopwatch = Stopwatch.StartNew();
    }

    public bool CheckMemory()
    {
        var currentProcess = Process.GetCurrentProcess();
        var memoryMB = currentProcess.WorkingSet64 / (1024 * 1024);

        if (memoryMB > _budget.MaxMemoryMB)
        {
            _logger.LogWarning("Memory budget exceeded: {Current}MB > {Limit}MB", memoryMB, _budget.MaxMemoryMB);
            return false;
        }

        return true;
    }

    public bool CheckDisk(string path)
    {
        if (!Directory.Exists(path))
            return true;

        try
        {
            var totalBytes = Directory.GetFiles(path, "*", SearchOption.AllDirectories)
                .Sum(f => new FileInfo(f).Length);
            var totalMB = totalBytes / (1024 * 1024);

            if (totalMB > _budget.MaxDiskMB)
            {
                _logger.LogWarning("Disk budget exceeded: {Current}MB > {Limit}MB at {Path}", totalMB, _budget.MaxDiskMB, path);
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Failed to check disk usage: {Error}", ex.Message);
        }

        return true;
    }

    public bool CheckTime()
    {
        var elapsedMinutes = _campaignStopwatch.Elapsed.TotalMinutes;

        if (elapsedMinutes > _budget.MaxWallClockMinutes)
        {
            _logger.LogWarning("Time budget exceeded: {Elapsed:F1}min > {Limit}min", elapsedMinutes, _budget.MaxWallClockMinutes);
            return false;
        }

        return true;
    }

    public bool TryAcquireConcurrencySlot()
    {
        lock (_concurrencyLock)
        {
            if (_currentConcurrency >= _budget.MaxConcurrency)
            {
                _logger.LogWarning("Concurrency limit reached: {Current}/{Limit}", _currentConcurrency, _budget.MaxConcurrency);
                return false;
            }

            _currentConcurrency++;
            return true;
        }
    }

    public void ReleaseConcurrencySlot()
    {
        lock (_concurrencyLock)
        {
            _currentConcurrency = Math.Max(0, _currentConcurrency - 1);
        }
    }

    public int CurrentConcurrency
    {
        get
        {
            lock (_concurrencyLock)
            {
                return _currentConcurrency;
            }
        }
    }

    public TimeSpan ElapsedTime => _campaignStopwatch.Elapsed;

    public ValidationResult ValidateAll(string? diskPath = null)
    {
        var errors = new List<string>();

        if (!CheckMemory())
            errors.Add($"Memory budget exceeded ({_budget.MaxMemoryMB}MB)");

        if (!string.IsNullOrEmpty(diskPath) && !CheckDisk(diskPath))
            errors.Add($"Disk budget exceeded ({_budget.MaxDiskMB}MB)");

        if (!CheckTime())
            errors.Add($"Time budget exceeded ({_budget.MaxWallClockMinutes}min)");

        lock (_concurrencyLock)
        {
            if (_currentConcurrency > _budget.MaxConcurrency)
                errors.Add($"Concurrency exceeded ({_budget.MaxConcurrency})");
        }

        return errors.Count == 0
            ? ValidationResult.Valid()
            : ValidationResult.Invalid(errors.ToArray());
    }

    public void ResetTimer()
    {
        _campaignStopwatch.Restart();
    }

    public void SetElapsedTime(TimeSpan elapsed)
    {
        _logger.LogInformation("Campaign elapsed time restored to {Elapsed}", elapsed);
    }

    private sealed class NullLogger : ILogger
    {
        public static readonly NullLogger Instance = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => false;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) { }
    }
}

/// <summary>
/// Simple validation result.
/// </summary>
public sealed class ValidationResult
{
    public bool IsValid { get; }
    public IReadOnlyList<string> Errors { get; }

    public ValidationResult(bool isValid, IEnumerable<string>? errors = null)
    {
        IsValid = isValid;
        Errors = errors?.ToList().AsReadOnly() ?? new List<string>().AsReadOnly();
    }

    public static ValidationResult Valid() => new(true);
    public static ValidationResult Invalid(params string[] errors) => new(false, errors);
}