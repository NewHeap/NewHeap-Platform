using NewHeap.Platform.Mapping;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging;
using NewHeap.Platform.Common.Attributes;
using NewHeap.Platform.Common.Models;
using NewHeap.Platform.Common.Utilities;
using System.Collections;
using System.ComponentModel;
using System.Linq.Expressions;
using System.Reflection;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Linq.Dynamic.Core;
using NewHeap.Platform.Common.Extensions;
using NewHeap.Platform.Common.Exceptions;
using NewHeap.Platform.Common.Models.Options;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using System.Text.Json;

namespace NewHeap.Platform.Common.Services;
internal record SearchClosure(string Value);
public interface ICollectionProcessingService
{
    Task<CollectionResultModel<TViewModel>> GetCollectionResultModelAsync<TEntity, TViewModel>(ICollectionRequestModel requestModel, IQueryable<TEntity> queryable, Func<IQueryable<TEntity>, CancellationToken, Task<IQueryable<TEntity>>>? resultQueryableFunc = null, CancellationToken cancellationToken = default)
        where TEntity : class
        where TViewModel : class;

    Task<CollectionResultModel<TViewModel>> GetCollectionResultModelAsync<TEntity, TViewModel>(ICollectionRequestModel requestModel, IQueryable<TEntity> queryable, Func<IQueryable<TEntity>, CancellationToken, Task<IQueryable<TEntity>>>? resultQueryableFunc = null, bool asNoTracking = true, CancellationToken cancellationToken = default)
        where TEntity : class
        where TViewModel : class;

    Task<CollectionResultModel<TViewModel>> GetCollectionResultModelAsync<TEntity, TViewModel>(ICollectionRequestModel requestModel, IQueryable<TEntity> queryable, Func<IQueryable<TEntity>, CancellationToken, Task<IQueryable<TEntity>>>? resultQueryableFunc = null, CancellationToken cancellationToken = default, params (Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)[] defaultOrderBy)
         where TEntity : class
         where TViewModel : class;

    Task<CollectionResultModel<TViewModel>> GetCollectionResultModelAsync<TEntity, TViewModel>(ICollectionRequestModel requestModel, IQueryable<TEntity> queryable, Func<IQueryable<TEntity>, CancellationToken, Task<IQueryable<TEntity>>>? resultQueryableFunc = null, bool asNoTracking = true, CancellationToken cancellationToken = default, params (Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)[] defaultOrderBy)
        where TEntity : class
        where TViewModel : class;

    Task<CollectionResultModel<TViewModel>> GetCollectionResultModelAsync<TEntity, TViewModel>(ICollectionRequestModel requestModel, IQueryable<TEntity> queryable, Action<CollectionProcessingOptionsBuilder<TEntity, TViewModel>> configureOptions, Func<IQueryable<TEntity>, CancellationToken, Task<IQueryable<TEntity>>>? resultQueryableFunc = null, bool asNoTracking = true, CancellationToken cancellationToken = default, params (Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)[] defaultOrderBy)
        where TEntity : class
        where TViewModel : class;

    Task<SimpleCollectionResultModel<TViewModel>> GetSimpleCollectionResultModelAsync<TEntity, TViewModel>(ICollectionRequestModel requestModel, IQueryable<TEntity> queryable, Func<IQueryable<TEntity>, CancellationToken, Task<IQueryable<TEntity>>>? resultQueryableFunc = null, CancellationToken cancellationToken = default)
        where TEntity : class
        where TViewModel : class;

    Task<SimpleCollectionResultModel<TViewModel>> GetSimpleCollectionResultModelAsync<TEntity, TViewModel>(ICollectionRequestModel requestModel, IQueryable<TEntity> queryable, Func<IQueryable<TEntity>, CancellationToken, Task<IQueryable<TEntity>>>? resultQueryableFunc = null, bool asNoTracking = true, CancellationToken cancellationToken = default)
        where TEntity : class
        where TViewModel : class;

    Task<SimpleCollectionResultModel<TViewModel>> GetSimpleCollectionResultModelAsync<TEntity, TViewModel>(ICollectionRequestModel requestModel, IQueryable<TEntity> queryable, Func<IQueryable<TEntity>, CancellationToken, Task<IQueryable<TEntity>>>? resultQueryableFunc = null, CancellationToken cancellationToken = default, params (Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)[] defaultOrderBy)
        where TEntity : class
        where TViewModel : class;

    Task<SimpleCollectionResultModel<TViewModel>> GetSimpleCollectionResultModelAsync<TEntity, TViewModel>(ICollectionRequestModel requestModel, IQueryable<TEntity> queryable, Func<IQueryable<TEntity>, CancellationToken, Task<IQueryable<TEntity>>>? resultQueryableFunc = null, bool asNoTracking = true, CancellationToken cancellationToken = default, params (Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)[] defaultOrderBy)
        where TEntity : class
        where TViewModel : class;

    Task<SimpleCollectionResultModel<TViewModel>> GetSimpleCollectionResultModelAsync<TEntity, TViewModel>(ICollectionRequestModel requestModel, IQueryable<TEntity> queryable, Action<CollectionProcessingOptionsBuilder<TEntity, TViewModel>> configureOptions, Func<IQueryable<TEntity>, CancellationToken, Task<IQueryable<TEntity>>>? resultQueryableFunc = null, bool asNoTracking = true, CancellationToken cancellationToken = default, params (Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)[] defaultOrderBy)
        where TEntity : class
        where TViewModel : class;

    Task<(IQueryable<TEntity> queryable, long totalCount, List<FilterCollectionRequestModel> filterResult, List<OrderByCollectionRequestModel> orderByResult)> ProcessQueryable<TEntity, TViewModel>(ICollectionRequestModel requestModel, IQueryable<TEntity> queryable, CancellationToken cancellationToken = default)
        where TEntity : class
        where TViewModel : class;
    Task<(IQueryable<TEntity> queryable, long totalCount, List<FilterCollectionRequestModel> filterResult, List<OrderByCollectionRequestModel> orderByResult)> ProcessQueryable<TEntity, TViewModel>(ICollectionRequestModel requestModel, IQueryable<TEntity> queryable, CancellationToken cancellationToken = default, params (Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)[] defaultOrderBy)
        where TEntity : class
        where TViewModel : class;

    Task<(IQueryable<TEntity> queryable, long totalCount, List<FilterCollectionRequestModel> filterResult, List<OrderByCollectionRequestModel> orderByResult)> ProcessQueryable<TEntity, TViewModel>(ICollectionRequestModel requestModel, IQueryable<TEntity> queryable, CollectionProcessingOptions<TEntity, TViewModel> options, CancellationToken cancellationToken = default, params (Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)[] defaultOrderBy)
        where TEntity : class
        where TViewModel : class;

    List<FilterCollectionRequestModel> ProcessFilter<TEntity, TViewModel>(ref IQueryable<TEntity> queryable, List<FilterCollectionRequestModel>? filterCollection)
        where TEntity : class
        where TViewModel : class;

    List<OrderByCollectionRequestModel> ProcessOrderBy<TEntity, TViewModel>(ref IQueryable<TEntity> queryable, List<OrderByCollectionRequestModel>? orderByCollection, params (Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)[] defaultOrderBy)
        where TEntity : class
        where TViewModel : class;

    List<OrderByCollectionRequestModel> ProcessOrderBy<TEntity, TViewModel>(ref IQueryable<TEntity> queryable, List<OrderByCollectionRequestModel>? orderByCollection)
        where TEntity : class
        where TViewModel : class;
    void ProcessSearch<TEntity, TViewModel>(ref IQueryable<TEntity> queryable, string? qSearch)
        where TEntity : class
        where TViewModel : class;

    void ProcessSearch<TEntity, TViewModel>(ref IQueryable<TEntity> queryable, string? qSearch, CollectionProcessingOptions<TEntity, TViewModel> options)
        where TEntity : class
        where TViewModel : class;

    int GetDefaultMaxItemsPerPage();
    int GetDefaultItemsPerPage();
}

public partial class CollectionProcessingService : ICollectionProcessingService
{
    private static readonly string[] CollectionFilterTokens = ["{any}", "{!any}", "{not any}", "{all}", "{!all}", "{not all}"];

    private static readonly string[] CollectionOrderTokens = ["{first:asc}", "{first:desc}", "{last:asc}", "{last:desc}"];

    protected readonly IMapper _mapper;
    private readonly NewHeapCommonSettings _settings;

    public CollectionProcessingService(
        IMapper mapper
        )
    {
        ArgumentNullException.ThrowIfNull(mapper);

        _mapper = mapper;
        _settings = new NewHeapCommonSettings();
    }

    public CollectionProcessingService(
        IMapper mapper,
        IOptions<NewHeapCommonSettings> settings)
    {
        ArgumentNullException.ThrowIfNull(mapper);
        ArgumentNullException.ThrowIfNull(settings);

        ValidateSettings(settings.Value);

        _mapper = mapper;
        _settings = settings.Value;
    }

    public virtual int GetDefaultMaxItemsPerPage()
    {
        return _settings.CollectionProcessingDefaultMaxItemsPerPage;
    }

    public virtual int GetDefaultItemsPerPage()
    {
        return _settings.CollectionProcessingDefaultItemsPerPage;
    }

    private static void ValidateSettings(NewHeapCommonSettings settings)
    {
        if (settings.CollectionProcessingDefaultItemsPerPage < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings),
                settings.CollectionProcessingDefaultItemsPerPage,
                "CollectionProcessingDefaultItemsPerPage must be at least one.");
        }

        if (settings.CollectionProcessingDefaultMaxItemsPerPage < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings),
                settings.CollectionProcessingDefaultMaxItemsPerPage,
                "CollectionProcessingDefaultMaxItemsPerPage must be at least one.");
        }

        if (settings.CollectionProcessingDefaultItemsPerPage > settings.CollectionProcessingDefaultMaxItemsPerPage)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings),
                settings.CollectionProcessingDefaultItemsPerPage,
                "CollectionProcessingDefaultItemsPerPage cannot exceed CollectionProcessingDefaultMaxItemsPerPage.");
        }

        if (settings.CollectionProcessingDeadlockMaxAttempts < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings),
                settings.CollectionProcessingDeadlockMaxAttempts,
                "CollectionProcessingDeadlockMaxAttempts must be at least one.");
        }
    }

    public void ProcessSearch<TEntity, TViewModel>(
        ref IQueryable<TEntity> queryable,
        string? qSearch
    )
        where TEntity : class
        where TViewModel : class
    {
        if (!string.IsNullOrWhiteSpace(qSearch))
        {
            var _queryable = queryable;
            Expression<Func<TEntity, bool>>? searchExpression = null;
            var parameter = Expression.Parameter(typeof(TEntity), "x");

            void processSearch(Type type, List<string>? prefixes = null)
            {
                var searchProperties = type
                        .GetProperties()
                        .Where(prop => prop.IsDefined(typeof(SearchableAttribute), false))
                    ;

                if (prefixes == null)
                {
                    prefixes = new List<string>();
                }

                if (searchProperties.Any())
                {
                    foreach (var searchProperty in searchProperties)
                    {
                        if (searchProperty.PropertyType == typeof(string)
                            || searchProperty.PropertyType == typeof(decimal)
                            || searchProperty.PropertyType == typeof(int)
                            || searchProperty.PropertyType == typeof(double)
                           )
                        {
                            var memberName =
                                $"{(prefixes.Any() ? string.Join(".", prefixes) + "." : "")}{searchProperty.Name}";

                            Expression member = parameter;

                            foreach (var memberNamePart in memberName.Split('.'))
                            {
                                member = Expression.PropertyOrField(member, memberNamePart);
                            }

                            if (searchProperty.PropertyType != typeof(string))
                            {
                                member = Expression.Call(member, typeof(object).GetMethod("ToString")!);
                            }

                            var closure = new SearchClosure($"%{qSearch}%");
                            var memberAccess = Expression.Property(Expression.Constant(closure),
                                closure.GetType().GetProperty("Value")!);

                            Expression body = NhCollectionTextMatch.CreateLike(member, memberAccess);

                            var dbg = body.ToString();
                            var subSearchExpression = Expression.Lambda<Func<TEntity, bool>>(body, parameter);

                            if (searchExpression == null)
                            {
                                searchExpression = subSearchExpression;
                            }
                            else
                            {
                                searchExpression = Expression.Lambda<Func<TEntity, bool>>(
                                    Expression.Or(searchExpression.Body, subSearchExpression.Body),
                                    searchExpression.Parameters);
                            }

                            continue;
                        }

                        if (searchProperty.PropertyType.IsClass)
                        {
                            var subPrefixes = new List<string>(prefixes.ToArray());
                            subPrefixes.Add(searchProperty.Name);

                            if (subPrefixes.Count > 2)
                            {
                                //TODO: until we implement per controller search definitions, we only allow one depth
                                continue;
                            }

                            var innerType = searchProperty.PropertyType;

                            if (typeof(IEnumerable).IsAssignableFrom(searchProperty.PropertyType) &&
                                searchProperty.PropertyType.IsGenericType)
                            {
                                // type is IEnumerable<T>;
                                if (innerType.IsGenericType &&
                                    innerType.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                                {
                                    innerType = innerType.GetGenericArguments()[0];
                                }
                                else
                                {
                                    // type implements/extends IEnumerable<T>;
                                    var enumType = innerType.GetInterfaces()
                                        .Where(t => t.IsGenericType &&
                                                    t.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                                        .Select(t => t.GenericTypeArguments[0]).FirstOrDefault();
                                    innerType = enumType ?? innerType;
                                }

                                //NOT supported (yet).
                                continue;
                            }

                            processSearch(innerType, subPrefixes);
                        }
                    }
                }
                else
                {
                    var isDebug =
                        Assembly.GetEntryAssembly()?
                            .GetCustomAttribute<DebuggableAttribute>()?
                            .DebuggingFlags.HasFlag(
                                DebuggableAttribute.DebuggingModes.DisableOptimizations)
                        ?? false;

                    if (isDebug)
                    {
                        throw new InvalidOperationException("Cannot search when no searchable properties are defined");
                    }
                }
            }

            processSearch(typeof(TViewModel));

            if (null != searchExpression)
            {
                queryable = _queryable.Where(searchExpression);
            }
        }
    }

    public List<FilterCollectionRequestModel> ProcessFilter<TEntity, TViewModel>(
        ref IQueryable<TEntity> queryable,
        List<FilterCollectionRequestModel>? filterCollection
    )
        where TEntity : class
        where TViewModel : class
    {
        var filterResult = new List<FilterCollectionRequestModel>();

        if (filterCollection != null && filterCollection.Any())
        {
            var filterProperties = typeof(TViewModel)
                    .GetProperties()
                    .Where(prop => prop.IsDefined(typeof(FilterableAttribute), false))
                ;

            if (filterProperties.Any())
            {
                var parameterIndex = new StrongBox<int>();
                foreach (var filter in filterCollection)
                {
                    var filterLambda = GetFilterLambdaCore<TEntity>(filter, filterProperties, parameterIndex);
                    if (filterLambda != null)
                    {
                        queryable = queryable.Where(filterLambda);
                    }

                    filterResult.Add(filter);
                }
            }
        }

        return filterResult;
    }

    protected bool IsFilterValid(FilterCollectionRequestModel filter, IEnumerable<PropertyInfo> filterProperties, out string? error)
    {
        var failure = ValidateFilterNode(filter, filterProperties);
        error = failure?.Message;

        return failure == null;
    }

    /// <summary>
    /// Checks one filter node of the attribute-based path: it has a key and an operator, the runtime
    /// knows the operator, and the key is a <see cref="FilterableAttribute"/> path. Returns the
    /// failure to throw, or <see langword="null"/> for a valid node.
    /// </summary>
    private static InvalidFilterCollectionResultException? ValidateFilterNode(
        FilterCollectionRequestModel? filter,
        IEnumerable<PropertyInfo> filterProperties)
    {
        if (filter == null || string.IsNullOrWhiteSpace(filter.Key) || string.IsNullOrWhiteSpace(filter.Operator))
        {
            return InvalidFilterNode();
        }

        if (!NhCollectionContractMetadata.IsSupportedFilterOperator(filter.Operator))
        {
            return InvalidFilterOperator(filter.Operator);
        }

        if (!IsFilterPathAllowed(filter.Key, filterProperties))
        {
            return InvalidFilterField(filter.Key);
        }

        return null;
    }

    // The messages are the ones each path has always answered with, so the 400 body stays the same.
    private static InvalidFilterCollectionResultException InvalidFilterNode(string message = "Invalid filter found")
    {
        return new InvalidFilterCollectionResultException(
            NhCollectionFailureCodes.InvalidFilter,
            message);
    }

    private static InvalidFilterCollectionResultException InvalidFilterOperator(string? @operator)
    {
        return new InvalidFilterCollectionResultException(
            NhCollectionFailureCodes.InvalidFilterOperator,
            $"Invalid operator '{@operator}'");
    }

    private static InvalidFilterCollectionResultException InvalidFilterField(string? key)
    {
        return new InvalidFilterCollectionResultException(
            NhCollectionFailureCodes.InvalidFilterField,
            $"Invalid filter field '{key}'");
    }

    private static InvalidFilterCollectionResultException OperatorNotApplicable(FilterCollectionRequestModel filter)
    {
        return new InvalidFilterCollectionResultException(
            NhCollectionFailureCodes.InvalidFilterOperator,
            $"The operator '{filter.Operator?.Trim()}' does not apply to filter field '{filter.Key}'");
    }

    /// <summary>
    /// Checks every dotted segment of a client filter key against the view-model type graph.
    /// The first segment must be one of <paramref name="filterProperties"/>; every later segment
    /// must be a <see cref="FilterableAttribute"/> property of the previous segment's type, or of
    /// its element type when that segment is a collection. A key that reaches a member the view
    /// model does not mark filterable is rejected, even when the entity has that member.
    /// </summary>
    private static bool IsFilterPathAllowed(string key, IEnumerable<PropertyInfo> filterProperties)
    {
        var allowedProperties = filterProperties;

        foreach (var segment in key.Split('.'))
        {
            var memberName = RemoveCollectionFilterToken(segment);
            var property = allowedProperties.FirstOrDefault(x => x.Name.Equals(memberName, StringComparison.OrdinalIgnoreCase));

            if (property == null)
            {
                return false;
            }

            var nextType = GetFilterCollectionItemType(property.PropertyType) ?? property.PropertyType;
            allowedProperties = nextType
                .GetProperties()
                .Where(prop => prop.IsDefined(typeof(FilterableAttribute), false))
                .ToArray();
        }

        return true;
    }

    /// <summary>
    /// Checks every dotted segment of every <c>+</c> part of a client order key against the view-model
    /// type graph, the way <see cref="IsFilterPathAllowed"/> checks a filter key, and builds the Dynamic
    /// LINQ ordering from the matched property names alone. The first segment must be one of
    /// <paramref name="orderByProperties"/>; every later segment must be an <see cref="OrderableAttribute"/>
    /// property of the type the previous segment reaches. A step into a collection must be followed by
    /// one segment that names a member of its items behind a lower-case <c>{first:asc}</c>,
    /// <c>{first:desc}</c>, <c>{last:asc}</c> or <c>{last:desc}</c> token, and that segment ends the part.
    /// A key that reaches an unknown or unmarked member, continues behind a scalar value, or contains
    /// any other text, such as operators or method calls, builds no ordering.
    /// </summary>
    private static bool TryBuildOrderablePath(
        string key,
        IReadOnlyCollection<PropertyInfo> orderByProperties,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? ordering)
    {
        ordering = null;
        var parts = new List<string>();

        foreach (var concatPart in key.Split('+'))
        {
            var allowedProperties = (IEnumerable<PropertyInfo>)orderByProperties;
            var path = new List<string>();
            var expectsCollectionItem = false;
            var ended = false;

            foreach (var segment in concatPart.Trim().Split('.'))
            {
                if (ended)
                {
                    return false;
                }

                var token = CollectionOrderTokens.FirstOrDefault(x => segment.StartsWith(x, StringComparison.Ordinal));
                if ((token != null) != expectsCollectionItem)
                {
                    return false;
                }

                var memberName = token == null ? segment : segment[token.Length..];
                var property = allowedProperties.FirstOrDefault(x => x.Name.Equals(memberName, StringComparison.OrdinalIgnoreCase));
                if (property == null)
                {
                    return false;
                }

                if (token != null)
                {
                    path.Add(GetCollectionOrderExpression(token, property.Name));
                    expectsCollectionItem = false;
                    ended = true;
                    continue;
                }

                path.Add(property.Name);

                var itemType = GetFilterCollectionItemType(property.PropertyType);
                expectsCollectionItem = itemType != null;
                allowedProperties = (itemType ?? property.PropertyType)
                    .GetProperties()
                    .Where(prop => prop.IsDefined(typeof(OrderableAttribute), false))
                    .ToArray();
            }

            if (expectsCollectionItem)
            {
                return false;
            }

            parts.Add(string.Join('.', path));
        }

        ordering = string.Join(" + ", parts);
        return true;
    }

    /// <summary>
    /// The Dynamic LINQ expression of an order step into a collection, as the order key tokens have
    /// always produced it.
    /// </summary>
    private static string GetCollectionOrderExpression(string token, string memberName)
    {
        return token switch
        {
            "{first:asc}" or "{last:asc}" => $"OrderBy(sub => sub.{memberName}).First()",
            _ => $"OrderByDescending(sub => sub.{memberName}).Last()"
        };
    }

    private static string RemoveCollectionFilterToken(string segment)
    {
        foreach (var token in CollectionFilterTokens)
        {
            if (segment.EndsWith(token, StringComparison.OrdinalIgnoreCase))
            {
                return segment[..^token.Length];
            }
        }

        return segment;
    }

    /// <summary>
    /// Returns the element type when a filter path step is a collection, so that validation and
    /// predicate building agree on where a key continues inside the collection items.
    /// </summary>
    private static Type? GetFilterCollectionItemType(Type type)
    {
        if (type == typeof(string))
        {
            return null;
        }

        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>))
        {
            return type.GetGenericArguments()[0];
        }

        return type.GetInterfaces()
            .Where(x => x.IsGenericType && x.GetGenericTypeDefinition() == typeof(IEnumerable<>))
            .Select(x => x.GetGenericArguments()[0])
            .FirstOrDefault();
    }

    public static string? GetExpressionConstantString(object? value)
    { 
        if(value == null)
        {
            return null;
        } else if(value is DateTime || value is DateTime?)
        {
            return ((DateTime)value).ToString(Constants.DateTimeOffset.StringFormat);
        } else if(value is DateTimeOffset || value is DateTimeOffset?)
        {
            return ((DateTimeOffset)value).ToString(Constants.DateTimeOffset.StringFormat);
        }
        else
        {
            return value.ToString();
        }
    }

    /// <summary>
    /// The filter value as a constant of the member's type. The value is converted before the query
    /// runs, so a value the type cannot hold fails with <see cref="InvalidFilterCollectionResultException"/>,
    /// which the base controllers return as <c>400</c>, instead of failing when the query executes.
    /// A date and time becomes an instant in UTC on every provider and host: <c>Z</c> and an offset
    /// keep their instant, and a value with neither, or a date alone, is read as UTC, never in the
    /// zone of the host. PostgreSQL accepts nothing but UTC for <c>timestamp with time zone</c>.
    /// </summary>
    protected static UnaryExpression? GetExpressionConstant(Type type, object? value)
    {
        return GetFilterConstant(type, value, key: null);
    }

    private static UnaryExpression GetFilterConstant(Type type, object? value, string? key)
    {
        var converted = ConvertFilterValue(type, value, key);
        // A captured value, so EF sends it as a parameter and reuses the query when only values change.
        Expression<Func<object?>> closure = () => converted;

        return Expression.Convert(closure.Body, type);
    }

    private static object? ConvertFilterValue(Type type, object? value, string? key)
    {
        if (value == null)
        {
            // A member that cannot be null cannot equal null either; the query would fail when EF
            // reads the parameter.
            if (type.IsValueType && Nullable.GetUnderlyingType(type) == null)
            {
                throw InvalidFilterValue(key, dateTime: false);
            }

            return null;
        }

        var valueType = Nullable.GetUnderlyingType(type) ?? type;
        if (valueType == typeof(DateTime) || valueType == typeof(DateTimeOffset))
        {
            var instant = ReadFilterInstant(value, nullable: valueType != type, key);
            if (instant is not { } utc)
            {
                return null;
            }

            return valueType == typeof(DateTime) ? (object)utc.UtcDateTime : utc;
        }

        try
        {
            return TypeDescriptor.GetConverter(type).ConvertFrom(GetExpressionConstantString(value)!);
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException
            or InvalidCastException or NotSupportedException or OverflowException)
        {
            throw InvalidFilterValue(key, dateTime: false);
        }
    }

    /// <summary>
    /// A date and time filter value as an instant in UTC. A <see cref="DateTime"/>, as a JSON body
    /// binds it, keeps its instant by its kind, and an unspecified kind is UTC. Text is read with the
    /// invariant culture, as UTC when it has no zone. Empty text is null for a nullable member and
    /// the earliest value otherwise, as the type converters read it.
    /// </summary>
    private static DateTimeOffset? ReadFilterInstant(object value, bool nullable, string? key)
    {
        switch (value)
        {
            case DateTimeOffset dateTimeOffset:
                return dateTimeOffset.ToUniversalTime();
            case DateTime dateTime:
                return UtcInstant(dateTime);
            case IConvertible convertible when convertible.GetTypeCode() == TypeCode.DateTime:
                return UtcInstant(convertible.ToDateTime(CultureInfo.InvariantCulture));
        }

        var text = value.ToString()?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return nullable ? null : DateTimeOffset.MinValue;
        }

        if (!DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
        {
            throw InvalidFilterValue(key, dateTime: true);
        }

        return parsed.ToUniversalTime();
    }

    private static DateTimeOffset UtcInstant(DateTime dateTime)
    {
        return dateTime.Kind switch
        {
            DateTimeKind.Local => new DateTimeOffset(dateTime.ToUniversalTime()),
            DateTimeKind.Utc => new DateTimeOffset(dateTime),
            _ => new DateTimeOffset(DateTime.SpecifyKind(dateTime, DateTimeKind.Utc))
        };
    }

    /// <summary>
    /// The text of one value of an <c>IN</c> or <c>NOT IN</c> list. A date and time, also inside a
    /// JSON array, is written in the round-trip format, so its zone survives the host's culture.
    /// </summary>
    private static string? ListValueText(object? value)
    {
        return value switch
        {
            DateTime dateTime => dateTime.ToString("o", CultureInfo.InvariantCulture),
            DateTimeOffset dateTimeOffset => dateTimeOffset.ToString("o", CultureInfo.InvariantCulture),
            IConvertible convertible when convertible.GetTypeCode() == TypeCode.DateTime =>
                convertible.ToDateTime(CultureInfo.InvariantCulture).ToString("o", CultureInfo.InvariantCulture),
            _ => value?.ToString()
        };
    }

    private static InvalidFilterCollectionResultException InvalidFilterValue(string? key, bool dateTime)
    {
        var message = key == null ? "Invalid filter value" : $"Invalid value for filter field '{key}'";
        return new InvalidFilterCollectionResultException(
            NhCollectionFailureCodes.InvalidFilterValue,
            dateTime
                ? message + ": expected a date and time such as 2026-11-01T09:00:00Z"
                : message);
    }

    /// <summary>
    /// The values of an <c>IN</c> or <c>NOT IN</c> filter: a comma-separated text, a JSON array as
    /// Newtonsoft.Json or System.Text.Json binds it, or another list. A single other value is a list
    /// of one. A missing value is invalid; an empty array is an empty list.
    /// </summary>
    private static IReadOnlyList<string?> ReadListValues(FilterCollectionRequestModel filter)
    {
        switch (filter.Value)
        {
            case null:
                throw InvalidFilterValue(filter.Key, dateTime: false);
            case string text:
                return text.Split(',');
            case JsonElement { ValueKind: JsonValueKind.Array } array:
                return array.EnumerateArray().Select(JsonListValueText).ToArray();
            case JsonElement { ValueKind: JsonValueKind.String } element:
                return element.GetString()!.Split(',');
            case JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined }:
                throw InvalidFilterValue(filter.Key, dateTime: false);
            case JsonElement element:
                return [element.GetRawText()];
            case IEnumerable values:
                return values.Cast<object?>().Select(ListValueText).ToArray();
            default:
                return [ListValueText(filter.Value)];
        }
    }

    private static string? JsonListValueText(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            _ => element.GetRawText()
        };
    }

    protected Expression<Func<T, bool>>? GetFilterLambda<T>(FilterCollectionRequestModel filter,
        IEnumerable<PropertyInfo> filterProperties, ParameterExpression? parameter = null, bool skipValidation = false)
    {
        return GetFilterLambdaCore<T>(filter, filterProperties,
            new StrongBox<int>(parameter == null ? 0 : 1), parameter, skipValidation);
    }

    // skipValidation skips the check of this node's own key and operator. skipNestedValidation also
    // skips the check of its Ands and Ors nodes; only a caller that validated the complete filter
    // tree passes it.
    private Expression<Func<T, bool>>? GetFilterLambdaCore<T>(FilterCollectionRequestModel filter,
        IEnumerable<PropertyInfo> filterProperties, StrongBox<int> parameterIndex,
        ParameterExpression? parameter = null, bool skipValidation = false, bool skipNestedValidation = false)
    {
        if (!skipValidation)
        {
            var failure = ValidateFilterNode(filter, filterProperties);
            if (failure != null)
            {
                throw failure;
            }
        }

        // Number new parameters within this filter collection; EF includes their names in query-cache hashes.
        parameter ??= Expression.Parameter(typeof(T), "x" + (++parameterIndex.Value).ToString(CultureInfo.InvariantCulture));

        Expression member = parameter;
        var didCollectionHit = false;
        Expression? body = null;
        var collectionMethodName = "any";

        var keyParts = filter.Key.Split('.').ToList();
        for (var i = 0; i < keyParts.Count; i++)
        {
            // A collection step continues inside its items with the quantifier of that step's token.
            var collectionItemType = i == 0
                ? null
                : GetFilterCollectionItemType(member.Type);

            if (collectionItemType != null)
            {
                var remainderParts = keyParts.Skip(i);

                var parameter2 = Expression.Parameter(collectionItemType, "x" + (++parameterIndex.Value).ToString(CultureInfo.InvariantCulture));

                var filter2 = new FilterCollectionRequestModel
                {
                    Key = string.Join(".", remainderParts),
                    Operator = filter.Operator,
                    Value = filter.Value
                };

                dynamic? lambda2 = typeof(CollectionProcessingService)
                    .GetMethod(nameof(GetFilterLambdaCore), BindingFlags.Instance | BindingFlags.NonPublic)!
                    .MakeGenericMethod(collectionItemType)
                    // Unwrapped, so an invalid value inside the items stays an invalid filter.
                    .Invoke(this, BindingFlags.DoNotWrapExceptions, binder: null,
                        new object[] { filter2, filterProperties, parameterIndex, parameter2, true, true }, culture: null);

                if (collectionMethodName == "any" || collectionMethodName == "!any")
                {
                    var anyMethod = typeof(Enumerable)
                        .GetMethods(BindingFlags.Static | BindingFlags.Public)
                        .First(m => m.Name == "Any" && m.GetParameters().Count() == 2);
                    var anyMethodConstructed = anyMethod.MakeGenericMethod(collectionItemType);

                    body = Expression.Call(
                        anyMethodConstructed,
                        member,
                        lambda2
                    );

                    if (collectionMethodName == "!any")
                    {
                        body = Expression.Not(body);
                    }
                }
                else if (collectionMethodName == "all" || collectionMethodName == "!all")
                {
                    var allMethod = typeof(Enumerable)
                        .GetMethods(BindingFlags.Static | BindingFlags.Public)
                        .First(m => m.Name == "All" && m.GetParameters().Count() == 2);
                    var allMethodConstructed = allMethod.MakeGenericMethod(collectionItemType);

                    body = Expression.Call(
                        allMethodConstructed,
                        member,
                        lambda2
                    );

                    if (collectionMethodName == "!all")
                    {
                        body = Expression.Not(body);
                    }
                }
                else
                {
                    throw new Exception("Collection method name not found.");
                }

                didCollectionHit = true;
                break;
            }

            var keyPart = keyParts[i];

            if (keyPart.ToLower().Contains("{any}"))
            {
                collectionMethodName = "any";
                keyPart = keyPart.Replace("{any}", "", StringComparison.OrdinalIgnoreCase);
            }
            else if (keyPart.ToLower().Contains("{!any}") || keyPart.ToLower().Contains("{not any}"))
            {
                collectionMethodName = "!any";
                keyPart = keyPart.Replace("{!any}", "", StringComparison.OrdinalIgnoreCase);
                keyPart = keyPart.Replace("{not any}", "", StringComparison.OrdinalIgnoreCase);
            }
            else if (keyPart.ToLower().Contains("{all}"))
            {
                collectionMethodName = "all";
                keyPart = keyPart.Replace("{all}", "", StringComparison.OrdinalIgnoreCase);
            }
            else if (keyPart.ToLower().Contains("{!all}") || keyPart.ToLower().Contains("{not all}"))
            {
                collectionMethodName = "!all";
                keyPart = keyPart.Replace("{!all}", "", StringComparison.OrdinalIgnoreCase);
                keyPart = keyPart.Replace("{not all}", "", StringComparison.OrdinalIgnoreCase);
            }
            else
            {
                collectionMethodName = "any";
            }

            member = Expression.PropertyOrField(member, keyPart);
        }

        if (!didCollectionHit)
        {
            body = CreateFilterBody(member, filter);
        }

        if (filter.Ands != null)
        {
            foreach (var andFilter in filter.Ands)
            {
                var andFilterLambda = GetFilterLambdaCore<T>(andFilter, filterProperties, parameterIndex, parameter,
                    skipValidation: skipNestedValidation, skipNestedValidation: skipNestedValidation)!;
                body = Expression.AndAlso(body!, andFilterLambda.Body);
            }
        }

        if (filter.Ors != null)
        {
            foreach (var andFilter in filter.Ors)
            {
                var andFilterLambda = GetFilterLambdaCore<T>(andFilter, filterProperties, parameterIndex, parameter,
                    skipValidation: skipNestedValidation, skipNestedValidation: skipNestedValidation);
                body = Expression.OrElse(body!, andFilterLambda!.Body);
            }
        }

        return Expression.Lambda<Func<T, bool>>(body!, parameter);
    }

    /// <summary>
    /// The predicate of one filter node on <paramref name="member"/>. An operator the runtime does not
    /// know, or one that does not apply to the member's type, fails as an invalid filter instead of
    /// leaving the predicate empty.
    /// </summary>
    private static Expression CreateFilterBody(Expression member, FilterCollectionRequestModel filter)
    {
        switch (filter.Operator?.Trim().ToUpperInvariant())
        {
            case "IS":
            case "==":
                return CreateComparison(Expression.Equal, member, filter);
            case "IS NOT":
            case "!=":
                return CreateComparison(Expression.NotEqual, member, filter);
            case ">":
                return CreateComparison(Expression.GreaterThan, member, filter);
            case ">=":
                return CreateComparison(Expression.GreaterThanOrEqual, member, filter);
            case "<":
                return CreateComparison(Expression.LessThan, member, filter);
            case "<=":
                return CreateComparison(Expression.LessThanOrEqual, member, filter);
            case "IN":
                return CreateListMatch(member, filter, negate: false);
            case "NOT IN":
                return CreateListMatch(member, filter, negate: true);
            case "LIKE":
                return CreateTextMatch(member, filter, negate: false);
            case "NOT LIKE":
                return CreateTextMatch(member, filter, negate: true);
            default:
                throw InvalidFilterOperator(filter.Operator);
        }
    }

    private static Expression CreateComparison(
        Func<Expression, Expression, BinaryExpression> comparison,
        Expression member,
        FilterCollectionRequestModel filter)
    {
        var constant = GetFilterConstant(member.Type, filter.Value, filter.Key);

        try
        {
            return comparison(member, constant);
        }
        catch (InvalidOperationException)
        {
            // The member's type has no such operator, such as > on text or on a Boolean.
            throw OperatorNotApplicable(filter);
        }
    }

    /// <summary>
    /// <c>IN</c> matches a row whose member equals one of the values; <c>NOT IN</c> one whose member
    /// equals none of them. An empty list matches no rows for <c>IN</c> and excludes none for
    /// <c>NOT IN</c>, so an empty selection never widens an <c>IN</c> filter to every row.
    /// </summary>
    private static Expression CreateListMatch(Expression member, FilterCollectionRequestModel filter, bool negate)
    {
        var values = ReadListValues(filter);
        if (values.Count == 0)
        {
            return Expression.Constant(negate);
        }

        Expression? body = null;
        foreach (var value in values)
        {
            var constant = GetFilterConstant(member.Type, value?.Trim(), filter.Key);
            var comparison = negate
                ? Expression.NotEqual(member, constant)
                : Expression.Equal(member, constant);

            if (body == null)
            {
                body = comparison;
            }
            else
            {
                body = negate
                    ? Expression.AndAlso(body, comparison)
                    : Expression.OrElse(body, comparison);
            }
        }

        return body!;
    }

    /// <summary>
    /// <c>LIKE</c> matches text with the provider's <c>LIKE</c> through <see cref="NhCollectionTextMatch"/>.
    /// <c>NOT LIKE</c> matches the rows that <c>LIKE</c> does not, rows without text included, as
    /// <c>!=</c> includes them, on every provider.
    /// </summary>
    private static Expression CreateTextMatch(Expression member, FilterCollectionRequestModel filter, bool negate)
    {
        if (member.Type != typeof(string))
        {
            throw OperatorNotApplicable(filter);
        }

        var constant = GetFilterConstant(member.Type, filter.Value, filter.Key);
        var like = NhCollectionTextMatch.CreateLike(member, constant);
        if (!negate)
        {
            return like;
        }

        return Expression.OrElse(
            Expression.Equal(member, Expression.Constant(null, typeof(string))),
            Expression.Not(like));
    }

    protected List<OrderByCollectionRequestModel> _ProcessOrderBy<TEntity, TViewModel>(
        ref IQueryable<TEntity> queryable,
        List<OrderByCollectionRequestModel>? orderByCollection,
        List<(Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)> defaultOrderBy
    )
        where TEntity : class
        where TViewModel : class
    {
        var orderByResult = new List<OrderByCollectionRequestModel>();

        if (orderByCollection != null && orderByCollection.Any())
        {
            var orderByProperties = typeof(TViewModel)
                .GetProperties()
                .Where(prop => prop.IsDefined(typeof(OrderableAttribute), false))
                .ToArray();

            if (orderByProperties.Any())
            {
                // The orderings hold only the property names and tokens the key validation matched, never
                // the client's text, so nothing beyond the [Orderable] view-model graph reaches Dynamic LINQ.
                var orderings = new List<string>();
                foreach (var orderBy in orderByCollection)
                {
                    orderBy.Direction = (orderBy.Direction ?? "ASC").ToUpper();

                    if (string.IsNullOrWhiteSpace(orderBy.Key))
                    {
                        continue;
                    }

                    // A key that is not a complete [Orderable] path is skipped, as unknown keys always were.
                    if (!TryBuildOrderablePath(orderBy.Key, orderByProperties, out var ordering))
                    {
                        continue;
                    }

                    if (!orderBy.Direction.Equals("ASC") && !orderBy.Direction.Equals("DESC"))
                    {
                        orderBy.Direction = "ASC";
                    }

                    orderByResult.Add(orderBy);
                    orderings.Add(ordering);
                }

                if (orderByResult.Any())
                {
                    var count = 0;
                    foreach (var orderByItem in orderByResult)
                    {
                        var orderByKey = orderings[count];
                        count++;

                        switch (orderByItem?.Method)
                        {
                            case OrderByMethod.Default:
                                {
                                    if (count <= 1 || queryable is not IOrderedQueryable<TEntity> orderedQueryable)
                                    {
                                        queryable = queryable.OrderBy($"{orderByKey} {orderByItem.Direction}");
                                    }
                                    else
                                    {
                                        queryable = orderedQueryable.ThenBy($"{orderByKey} {orderByItem.Direction}");
                                    }

                                    break;
                                }
                            case OrderByMethod.Natural:
                                {
                                    if (count <= 1 || queryable is not IOrderedQueryable<TEntity> orderedQueryable)
                                    {
                                        queryable = queryable
                                            .OrderBy($"{orderByKey}.Length {orderByItem.Direction}")
                                            .ThenBy($"{orderByKey} {orderByItem.Direction}");
                                    }
                                    else
                                    {
                                        queryable = orderedQueryable
                                            .ThenBy($"{orderByKey}.Length {orderByItem.Direction}")
                                            .ThenBy($"{orderByKey} {orderByItem.Direction}");
                                        queryable = orderedQueryable.ThenBy($"{orderByKey} {orderByItem.Direction}");
                                    }

                                    break;
                                }
                            default:
                                throw new Exception("Method not supported.");
                        }
                    }
                }
            }
        }

        //Confirm order is present. We need a order by for Skip and Take results.
        if (!orderByResult.Any())
        {
            var defaultOrderByList = new List<string>();

            foreach (var orderByItem in defaultOrderBy)
            {
                //Todo: this seems hacky...
                var memberNameSplit = orderByItem.orderByKey.Body.Print().Split(".").ToList();
                memberNameSplit.RemoveAt(0);
                var memberName = string.Join(".", memberNameSplit);

                var sortOrderString = orderByItem.sortDirection == ListSortDirection.Descending
                    ? "DESC"
                    : "ASC";

                orderByResult.Add(new OrderByCollectionRequestModel { Key = memberName, Direction = sortOrderString });

                defaultOrderByList.Add($"{memberName} {sortOrderString}");
            }

            var qOrderBy = string.Join(", ", defaultOrderByList);
            queryable = queryable.OrderBy(qOrderBy);
        }

        return orderByResult;
    }

    public List<OrderByCollectionRequestModel> ProcessOrderBy<TEntity, TViewModel>(
        ref IQueryable<TEntity> queryable,
        List<OrderByCollectionRequestModel>? orderByCollection,
        params (Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)[] defaultOrderBy
    )
        where TEntity : class
        where TViewModel : class
    {
        return _ProcessOrderBy<TEntity, TViewModel>(ref queryable, orderByCollection, defaultOrderBy.ToList());
    }

    public List<OrderByCollectionRequestModel> ProcessOrderBy<TEntity, TViewModel>(
        ref IQueryable<TEntity> queryable,
        List<OrderByCollectionRequestModel>? orderByCollection
    )
        where TEntity : class
        where TViewModel : class
    {
        return _ProcessOrderBy<TEntity, TViewModel>(ref queryable, orderByCollection, new List<(Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)>());
    }


    protected async
        Task<(IQueryable<TEntity> queryable, long totalCount, List<FilterCollectionRequestModel> filterResult,
            List<OrderByCollectionRequestModel> orderByResult)> _ProcessQueryable<TEntity, TViewModel>(
            ICollectionRequestModel requestModel,
            IQueryable<TEntity> queryable,
            List<(Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)> defaultOrderBy,
            CancellationToken cancellationToken = default
        )
        where TEntity : class
        where TViewModel : class
    {
        ProcessSearch<TEntity, TViewModel>(ref queryable, requestModel.Search?.Trim());
        var filterResult = ProcessFilter<TEntity, TViewModel>(ref queryable, requestModel.Filter);
        var orderByResult = _ProcessOrderBy<TEntity, TViewModel>(ref queryable, requestModel.OrderBy, defaultOrderBy);

        var totalCount = await ExecuteDatabaseCommandAsync(
            token => queryable.GetType().GetInterfaces().Contains(typeof(IAsyncEnumerable<TEntity>))
                ? queryable.LongCountAsync(token)
                : Task.FromResult(queryable.LongCount()),
            cancellationToken);

        queryable = queryable
            .PageSkipTake(requestModel)
            .AsQueryable()
        ;

        return (queryable, totalCount, filterResult, orderByResult);
    }

    public virtual
        Task<(IQueryable<TEntity> queryable, long totalCount, List<FilterCollectionRequestModel> filterResult,
            List<OrderByCollectionRequestModel> orderByResult)> ProcessQueryable<TEntity, TViewModel>(
            ICollectionRequestModel requestModel,
            IQueryable<TEntity> queryable,
            CancellationToken cancellationToken = default,
            params (Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)[] defaultOrderBy
        )
        where TEntity : class
        where TViewModel : class
    {
        return _ProcessQueryable<TEntity, TViewModel>(
            requestModel,
            queryable,
            [.. defaultOrderBy],
            cancellationToken
        );
    }

    public virtual
    Task<(IQueryable<TEntity> queryable, long totalCount, List<FilterCollectionRequestModel> filterResult,
        List<OrderByCollectionRequestModel> orderByResult)> ProcessQueryable<TEntity, TViewModel>(
        ICollectionRequestModel requestModel,
        IQueryable<TEntity> queryable,
        CancellationToken cancellationToken = default
    )
        where TEntity : class
        where TViewModel : class
    {
        return _ProcessQueryable<TEntity, TViewModel>(
            requestModel,
            queryable,
            new List<(Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)>(),
            cancellationToken
        );
    }

    protected async Task<CollectionResultModel<TViewModel>> _GetCollectionResultModelAsync<TEntity, TViewModel>(
        ICollectionRequestModel requestModel,
        IQueryable<TEntity> queryable,
        List<(Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)> defaultOrderBy,
        Func<IQueryable<TEntity>, CancellationToken, Task<IQueryable<TEntity>>>? resultQueryableFunc = null,
        bool asNoTracking = true,
        CancellationToken cancellationToken = default
        )
        where TEntity : class
        where TViewModel : class
    {
        var defaultItemsPerPage = GetDefaultItemsPerPage();
        var defaultMaxItemsPerPage = GetDefaultMaxItemsPerPage();

        if (requestModel.ItemsPerPage < 1)
        {
            requestModel.ItemsPerPage = defaultItemsPerPage;
        }

        if (requestModel.ItemsPerPage > defaultMaxItemsPerPage)
        {
            requestModel.ItemsPerPage = defaultMaxItemsPerPage;
        }

        if (requestModel.Page < 1)
        {
            requestModel.Page = 1;
        }

        if (asNoTracking)
        { 
            queryable = queryable.AsNoTracking();
        }

        var processedResult = await _ProcessQueryable<TEntity, TViewModel>(
            requestModel,
            queryable,
            defaultOrderBy,
            cancellationToken: cancellationToken
        );

        if (requestModel is ICountOnlyCollectionRequestModel { CountOnly: true })
        {
            return CreateCountOnlyResult<TViewModel>(
                requestModel,
                processedResult.totalCount,
                processedResult.filterResult,
                processedResult.orderByResult);
        }

        queryable = processedResult.queryable;

        if (resultQueryableFunc != null)
        {
            queryable = await resultQueryableFunc.Invoke(queryable, cancellationToken);
        }

        var dbItems = await ExecuteDatabaseCommandAsync(
            token => queryable.GetType().GetInterfaces().Contains(typeof(IAsyncEnumerable<TEntity>))
                ? queryable.ToListAsync(token)
                : Task.FromResult(queryable.ToList()),
            cancellationToken);

        var items = typeof(TViewModel).Equals(typeof(TEntity))
            ? (List<TViewModel>)(object)dbItems
            : _mapper.Map<List<TViewModel>>(dbItems);

        return new CollectionResultModel<TViewModel>
        {
            Page = requestModel.Page,
            ItemsPerPage = requestModel.ItemsPerPage,
            OrderBy = processedResult.orderByResult,
            Filter = processedResult.filterResult,
            TotalCount = processedResult.totalCount,
            ResultCount = items.Count,
            Search = requestModel.Search,
            Items = items
        };
    }

    public virtual Task<CollectionResultModel<TViewModel>> GetCollectionResultModelAsync<TEntity, TViewModel>(
        ICollectionRequestModel requestModel,
        IQueryable<TEntity> queryable,
        Func<IQueryable<TEntity>, CancellationToken, Task<IQueryable<TEntity>>>? resultQueryableFunc = null,
        CancellationToken cancellationToken = default,
        params (Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)[] defaultOrderBy)
        where TEntity : class
        where TViewModel : class
    {
        return GetCollectionResultModelAsync<TEntity, TViewModel>(
            requestModel,
            queryable,
            resultQueryableFunc,
            asNoTracking: true,
            cancellationToken,
            defaultOrderBy
        );
    }

    public virtual Task<CollectionResultModel<TViewModel>> GetCollectionResultModelAsync<TEntity, TViewModel>(
       ICollectionRequestModel requestModel,
       IQueryable<TEntity> queryable,
       Func<IQueryable<TEntity>, CancellationToken, Task<IQueryable<TEntity>>>? resultQueryableFunc = null,
       bool asNoTracking = true,
       CancellationToken cancellationToken = default,
       params (Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)[] defaultOrderBy)
       where TEntity : class
       where TViewModel : class
    {
        return _GetCollectionResultModelAsync<TEntity, TViewModel>(
            requestModel,
            queryable,
            [.. defaultOrderBy],
            resultQueryableFunc,
            asNoTracking,
            cancellationToken
        );
    }


    public virtual Task<CollectionResultModel<TViewModel>> GetCollectionResultModelAsync<TEntity, TViewModel>(
        ICollectionRequestModel requestModel,
        IQueryable<TEntity> queryable,
        Func<IQueryable<TEntity>, CancellationToken, Task<IQueryable<TEntity>>>? resultQueryableFunc = null,
        CancellationToken cancellationToken = default
    )
        where TEntity : class
        where TViewModel : class
    {
        return GetCollectionResultModelAsync<TEntity, TViewModel>(
            requestModel,
            queryable,
            resultQueryableFunc,
            asNoTracking: true,
            cancellationToken
        );
    }

    public virtual Task<CollectionResultModel<TViewModel>> GetCollectionResultModelAsync<TEntity, TViewModel>(
        ICollectionRequestModel requestModel,
        IQueryable<TEntity> queryable,
        Func<IQueryable<TEntity>, CancellationToken, Task<IQueryable<TEntity>>>? resultQueryableFunc = null,
        bool asNoTracking = true,
        CancellationToken cancellationToken = default
    )
        where TEntity : class
        where TViewModel : class
    {
        return _GetCollectionResultModelAsync<TEntity, TViewModel>(
            requestModel,
            queryable,
            new List<(Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)>(),
            resultQueryableFunc,
            asNoTracking,
            cancellationToken
        );
    }


    protected async Task<SimpleCollectionResultModel<TViewModel>> _GetSimpleCollectionResultModelAsync<TEntity, TViewModel>(
        ICollectionRequestModel requestModel,
        IQueryable<TEntity> queryable,
        List<(Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)> defaultOrderBy,
        Func<IQueryable<TEntity>, CancellationToken, Task<IQueryable<TEntity>>>? resultQueryableFunc = null,
        bool asNoTracking = true,
        CancellationToken cancellationToken = default
        )
        where TEntity : class
        where TViewModel : class
    {
        var resultModel = await _GetCollectionResultModelAsync<TEntity, TViewModel>(
            requestModel,
            queryable,
            defaultOrderBy,
            resultQueryableFunc,
            asNoTracking,
            cancellationToken
        );

        return new SimpleCollectionResultModel<TViewModel>
        {
            Page = requestModel.Page,
            ItemsPerPage = requestModel.ItemsPerPage,
            TotalCount = resultModel.TotalCount,
            ResultCount = resultModel.ResultCount,
            Items = resultModel.Items
        };
    }

    public virtual Task<SimpleCollectionResultModel<TViewModel>> GetSimpleCollectionResultModelAsync<TEntity, TViewModel>(
        ICollectionRequestModel requestModel,
        IQueryable<TEntity> queryable,
        Func<IQueryable<TEntity>, CancellationToken, Task<IQueryable<TEntity>>>? resultQueryableFunc = null,
        CancellationToken cancellationToken = default,
        params (Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)[] defaultOrderBy)
        where TEntity : class
        where TViewModel : class
    {
        return GetSimpleCollectionResultModelAsync<TEntity, TViewModel>(
            requestModel,
            queryable,
            resultQueryableFunc,
            asNoTracking: true,
            cancellationToken
        );
    }

    public virtual Task<SimpleCollectionResultModel<TViewModel>> GetSimpleCollectionResultModelAsync<TEntity, TViewModel>(
        ICollectionRequestModel requestModel,
        IQueryable<TEntity> queryable,
        Func<IQueryable<TEntity>, CancellationToken, Task<IQueryable<TEntity>>>? resultQueryableFunc = null,
        bool asNoTracking = true,
        CancellationToken cancellationToken = default,
        params (Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)[] defaultOrderBy)
        where TEntity : class
        where TViewModel : class
    {
        return _GetSimpleCollectionResultModelAsync<TEntity, TViewModel>(
            requestModel,
            queryable,
            [.. defaultOrderBy],
            resultQueryableFunc,
            asNoTracking,
            cancellationToken
        );
    }

    public virtual Task<SimpleCollectionResultModel<TViewModel>> GetSimpleCollectionResultModelAsync<TEntity, TViewModel>(
        ICollectionRequestModel requestModel,
        IQueryable<TEntity> queryable,
        Func<IQueryable<TEntity>, CancellationToken, Task<IQueryable<TEntity>>>? resultQueryableFunc = null,
        CancellationToken cancellationToken = default
    )
        where TEntity : class
        where TViewModel : class
    {
        return GetSimpleCollectionResultModelAsync<TEntity, TViewModel>(
            requestModel,
            queryable,
            resultQueryableFunc,
            asNoTracking: true,
            cancellationToken
        );
    }

    public virtual Task<SimpleCollectionResultModel<TViewModel>> GetSimpleCollectionResultModelAsync<TEntity, TViewModel>(
        ICollectionRequestModel requestModel,
        IQueryable<TEntity> queryable,
        Func<IQueryable<TEntity>, CancellationToken, Task<IQueryable<TEntity>>>? resultQueryableFunc = null,
        bool asNoTracking = true,
        CancellationToken cancellationToken = default
    )
        where TEntity : class
        where TViewModel : class
    {
        return _GetSimpleCollectionResultModelAsync<TEntity, TViewModel>(
            requestModel,
            queryable,
            new List<(Expression<Func<TEntity, object>> orderByKey, ListSortDirection sortDirection)>(),
            resultQueryableFunc,
            asNoTracking,
            cancellationToken
        );
    }

    #region Helpers
    private static bool IsIEnumerable(Type type)
    {
        return type.IsGenericType
               && type.GetGenericTypeDefinition() == typeof(IEnumerable<>);
    }
    private static Type GetIEnumerableImpl(Type type)
    {
        // Get IEnumerable implementation. Either type is IEnumerable<T> for some T, 
        // or it implements IEnumerable<T> for some T. We need to find the interface.
        if (IsIEnumerable(type))
        {
            return type;
        }

        Type[] t = type.FindInterfaces((m, o) => IsIEnumerable(m), null);

        return t[0];
    }
    #endregion
}
