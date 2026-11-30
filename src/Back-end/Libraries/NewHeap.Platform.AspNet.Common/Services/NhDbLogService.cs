using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using NewHeap.Platform.AspNet.Common.DAL;
using NewHeap.Platform.AspNet.Common.DAL.Entities;
using NewHeap.Platform.AspNet.Common.Models.Options;
using NewHeap.Platform.Common;
using System.Globalization;

namespace NewHeap.Platform.AspNet.Common.Services;

public partial class NhDbLogService : NhDbLogService<
    NhLog, 
    NhUser, 
    NhLogMessageArgument, 
    NhLogMessageTranslated, 
    NhLogFile, 
    NhDivision, 
    NhDivisionUser, 
    NhDivisionRole, 
    NhDivisionUserRole, 
    NhDivisionRoleClaim>
{
    public NhDbLogService(
        IOptions<DbLogServiceSettings> logSettings,
        IRepository<NhLog> logRepository,
        IHttpContextAccessor httpContextAccessor,
        IStringLocalizer<NhDbLogService> logLocalizer,
        IOptions<NewHeapAspNetCommonSettings> settings,
        ILogger<NhDbLogService> logger
    ) : base(logSettings, logRepository, httpContextAccessor, logLocalizer, settings, logger)
    {
    }
}

public interface INhDbLogService
{
    /// <summary>
    /// Returns the latest message for an object and optional tag in an explicit division.
    /// Null means no retained match or no read support in the registered log service.
    /// Callers authorize access before reading technical diagnostics.
    /// </summary>
    Task<string?> GetLatestMessageAsync(
        string objectType,
        string objectId,
        Guid? divisionId,
        string? tag = null,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult<string?>(null);
    }

    Task LogAsync(string message, LogType type = LogType.Unknown, string? tag = null, string?[]? messageArguments = null, LogAction action = LogAction.Unknown, LogSource source = LogSource.Unknown, string? objectType = null, string? objectTypeFull = null, string? objectId = null, Guid? userId = null, (string name, Stream contentStream)[]? files = null, DateTimeOffset? overrideCreationDateTime = null, bool doSaveChanges = true, DbContext? dbContext = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes with an explicit division, including <see langword="null"/> for a global log,
    /// without using the current HTTP request. Background workers use the persisted operation scope.
    /// </summary>
    Task LogAsync(Guid? divisionId, string message, LogType type = LogType.Unknown, string? tag = null, string?[]? messageArguments = null, LogAction action = LogAction.Unknown, LogSource source = LogSource.Unknown, string? objectType = null, string? objectTypeFull = null, string? objectId = null, Guid? userId = null, (string name, Stream contentStream)[]? files = null, DateTimeOffset? overrideCreationDateTime = null, bool doSaveChanges = true, DbContext? dbContext = null, CancellationToken cancellationToken = default);
}

public abstract partial class NhDbLogService<
    TLog,
    TUser,
    TLogMessageArgument,
    TLogMessageTranslated,
    TLogFile,
    TDivision,
    TDivisionUser,
    TDivisionRole,
    TDivisionUserRole,
    TDivisionRoleClaim
    > : INhDbLogService 
    where TLog : NhLog<TUser, TLogMessageArgument, TLogMessageTranslated, TLogFile, TDivision, TDivisionUser, TDivisionRole, TDivisionUserRole, TDivisionRoleClaim>, new()
    where TUser : NhUser<TDivision, TDivisionUser, TDivisionUserRole, TDivisionRole, TDivisionRoleClaim, TUser>
    where TLogMessageArgument : NhLogMessageArgument, new()
    where TLogMessageTranslated : NhLogMessageTranslated, new()
    where TLogFile : NhLogFile, new()
    where TDivision : NhDivision<TDivisionUser, TDivisionUserRole, TDivisionRole, TDivisionRoleClaim, TDivision, TUser>
    where TDivisionRole : NhDivisionRole<TDivisionUserRole, TDivisionRoleClaim, TDivisionUser, TDivisionRole, TDivision, TUser>
    where TDivisionUser : NhDivisionUser<TDivisionUserRole, TDivisionUser, TDivisionRole, TDivisionRoleClaim, TDivision, TUser>
    where TDivisionUserRole : NhDivisionUserRole<TDivisionUser, TDivisionRole, TDivisionRoleClaim, TDivisionUserRole, TDivision, TUser>
    where TDivisionRoleClaim : NhDivisionRoleClaim
{
    protected readonly IHttpContextAccessor _httpContextAccessor;
    protected readonly IStringLocalizer _logLocalizer;
    protected readonly IRepository<TLog> _logRepository;
    protected readonly DbLogServiceSettings _logSettings;
    protected readonly NewHeapAspNetCommonSettings _settings;
    protected readonly ILogger _logger;

    public NhDbLogService(
        IOptions<DbLogServiceSettings> logSettings,
        IRepository<TLog> logRepository,
        IHttpContextAccessor httpContextAccessor,
        IStringLocalizer<NhDbLogService> logLocalizer,
        IOptions<NewHeapAspNetCommonSettings> settings,
        ILogger logger
    )
    {
        _logSettings = logSettings.Value;
        _logRepository = logRepository;
        _logLocalizer = logLocalizer;
        _httpContextAccessor = httpContextAccessor;
        _settings = settings.Value;
        _logger = logger;
    }

    public virtual IQueryable<TLog> GetQueryable()
    {
        return _logRepository.GetAll();
    }

    /// <inheritdoc />
    public virtual Task<string?> GetLatestMessageAsync(
        string objectType,
        string objectId,
        Guid? divisionId,
        string? tag = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(objectType);
        ArgumentException.ThrowIfNullOrWhiteSpace(objectId);

        var query = GetQueryable().AsNoTracking()
            .Where(log => log.ObjectType == objectType && log.ObjectId == objectId && log.DivisionId == divisionId);
        if (tag is not null)
        {
            query = query.Where(log => log.Tag == tag);
        }

        return query.OrderByDescending(log => log.CreationDateTime)
            .ThenByDescending(log => log.Id)
            .Select(log => (string?)log.Message)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public virtual Task LogAsync(
        string message,
        LogType type = LogType.Unknown,
        string? tag = null,
        string?[]? messageArguments = null,
        LogAction action = LogAction.Unknown,
        LogSource source = LogSource.Unknown,
        string? objectType = null,
        string? objectTypeFull = null,
        string? objectId = null,
        Guid? userId = null,
        (string name, Stream contentStream)[]? files = null,
        DateTimeOffset? overrideCreationDateTime = null,
        bool doSaveChanges = true,
        DbContext? dbContext = null,
        CancellationToken cancellationToken = default
    )
    {
        return LogAsync(
            _httpContextAccessor?.HttpContext?.Request?.GetActiveDivisionId(),
            message, type, tag, messageArguments, action, source, objectType, objectTypeFull,
            objectId, userId, files, overrideCreationDateTime, doSaveChanges, dbContext, cancellationToken);
    }

    /// <summary>
    /// Writes in the supplied division; null explicitly means global, even during an HTTP request.
    /// </summary>
    public virtual async Task LogAsync(
        Guid? divisionId,
        string message,
        LogType type = LogType.Unknown,
        string? tag = null,
        string?[]? messageArguments = null,
        LogAction action = LogAction.Unknown,
        LogSource source = LogSource.Unknown,
        string? objectType = null,
        string? objectTypeFull = null,
        string? objectId = null,
        Guid? userId = null,
        (string name, Stream contentStream)[]? files = null,
        DateTimeOffset? overrideCreationDateTime = null,
        bool doSaveChanges = true,
        DbContext? dbContext = null,
        CancellationToken cancellationToken = default)
    {
        var targetDbContext = dbContext ?? _logRepository.Context;

        TLog log = new()
        {
            Version = 2,
            Message = message,
            Tag = tag,
            ObjectId = objectId,
            ObjectType = objectType,
            ObjectTypeFull = objectTypeFull,
            Action = action,
            Type = type,
            UserId = userId,
            Source = source,
            DivisionId = divisionId,
            MessageTranslateds = [],
            MessageArguments = [],
            Files = []
        };

        if (overrideCreationDateTime.HasValue)
        {
            log.CreationDateTime = overrideCreationDateTime.Value;
        }

        await targetDbContext.Set<TLog>().AddAsync(log, cancellationToken);

        if (messageArguments?.Any() == true)
        {
            log.MessageArguments ??= [];

            for (var i = 0; i < messageArguments.Length; i++)
            {
                TLogMessageArgument logMessageArgument = new() { Index = i, Value = messageArguments[i] };

                if (!string.IsNullOrWhiteSpace(logMessageArgument.Value))
                {
                    logMessageArgument.Value = logMessageArgument.StringGuidelineMaxLength(x => x.Value);
                }

                log.MessageArguments.Add(logMessageArgument);
            }
        }

        var cultures = _settings.SupportedCulturesDbLogging.ToList();

        if (!cultures.Any())
        {
            cultures.Add(
                string.IsNullOrWhiteSpace(_settings.DefaultCulture) ? "en-US" : _settings.DefaultCulture
            );
        }

        var originCulture = CultureInfo.CurrentCulture;
        var originUICulture = CultureInfo.CurrentUICulture;

        log.MessageTranslateds ??= [];

        foreach (var culture in cultures)
        {
            LocalizedString? localizedMessage = null;

            CultureInfo cultureInfo = new(culture);
            CultureInfo.CurrentCulture = cultureInfo;
            CultureInfo.CurrentUICulture = cultureInfo;

            try
            {
                var inputMsg = log.StringGuidelineMaxLength(x => x.Message);
                localizedMessage = _logLocalizer.GetString(inputMsg ?? "", [.. messageArguments!]);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(
                    exception,
                    "Could not localize an audit log message for culture {Culture}.",
                    culture);
            }

            log.MessageTranslateds.Add(new TLogMessageTranslated
            {
                Culture = culture,
                Message = localizedMessage ?? log.StringGuidelineMaxLength(x => x.Message)!
            });
        }

        CultureInfo.CurrentCulture = originCulture;
        CultureInfo.CurrentUICulture = originUICulture;

        log.Message = log.StringGuidelineMaxLength(x => x.Message)!;

        if (files?.Any() == true)
        {
            if (string.IsNullOrWhiteSpace(_logSettings.RootDirectory))
            {
                throw new InvalidOperationException("The audit log file directory is not specified.");
            }

            if (!Directory.Exists(_logSettings.RootDirectory))
            {
                throw new InvalidOperationException("The audit log file directory does not exist.");
            }

            try
            {
                if (log.Id == Guid.Empty)
                {
                    log.Id = Guid.NewGuid();
                }

                var logDirectory = Path.Combine(_logSettings.RootDirectory, log.Id.ToString());
                Directory.CreateDirectory(logDirectory);

                foreach (var (name, contentStream) in files)
                {
                    //Make 10 attempts of file naming and saving.
                    for (var i = 0; i < 10; i++)
                    {
                        var filePath = Path.Combine(logDirectory, $"{GetRandomString(5)}_{name}");
                        if (File.Exists(filePath))
                        {
                            continue;
                        }

                        using (var fileStream = File.Create(filePath))
                        {
                            contentStream.Seek(0, SeekOrigin.Begin);
                            contentStream.CopyTo(fileStream);
                        }

                        TLogFile logFile = new() { OriginalFileName = name, FilePath = filePath, LogId = log.Id };

                        log.Files.Add(logFile);
                        break;
                    }
                }
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Could not persist {FileCount} audit log attachment(s) for audit log {AuditLogId}.",
                    files.Length,
                    log.Id);
            }
        }

        if (log.Version >= 2)
        {
            if (log.Files.Any()
                || log.MessageArguments.Any()
                || log.MessageTranslateds.Any())
            {
                log.AdditionalData = new NhLogAdditionalData<TLogMessageArgument, TLogMessageTranslated, TLogFile>()
                {
                    MessageArguments = [.. log.MessageArguments],
                    MessageTranslateds = [.. log.MessageTranslateds],
                    Files = [.. log.Files],
                };

                log.Files.Clear();
                log.MessageArguments.Clear();
                log.MessageTranslateds.Clear();
                log.AdditionalDataProcessed = false; // 2 be sure.
            }
            else
            {
                log.AdditionalDataProcessed = true;
            }
        }

        if (doSaveChanges)
        {
            await SaveChanges(targetDbContext, cancellationToken);
        }

    }

    public virtual async Task SaveChanges()
    {
        await SaveChanges(_logRepository.Context);
    }

    public virtual async Task SaveChanges(DbContext targetDbContext, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(targetDbContext);

        await targetDbContext.SaveChangesAsync(cancellationToken);
    }

    protected static string GetRandomString(int length)
    {
        Random random = new();
        const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        return new string(Enumerable.Repeat(chars, length)
            .Select(s => s[random.Next(s.Length)]).ToArray());
    }
}
