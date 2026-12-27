using System.Text.Json;
using FluentValidation;
using MediatR;
using ValidationException = Gise.Exceptions.ValidationException;

namespace Gise.Notification.Application.Behaviors;

public sealed class ValidationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IEnumerable<IValidator<TRequest>> _validators;

    public ValidationBehavior(IEnumerable<IValidator<TRequest>> validators)
    {
        _validators = validators;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (!_validators.Any())
            return await next(cancellationToken);

        var context = new ValidationContext<TRequest>(request);

        var failures = (await Task.WhenAll(_validators.Select(v => v.ValidateAsync(context, cancellationToken))))
            .SelectMany(result => result.Errors)
            .ToList();

        if (failures.Count > 0)
        {
            var errors = failures
                .GroupBy(failure => ToCamelCasePath(failure.PropertyName))
                .ToDictionary(g => g.Key, g => g.Select(failure => failure.ErrorMessage).ToArray());

            throw new ValidationException(errors);
        }

        return await next(cancellationToken);
    }

    private static string ToCamelCasePath(string path)
        => string.Join('.', path.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}
