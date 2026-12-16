using FluentValidation;

namespace MGH.Core.Application.Pipelines.Validation;

public static class ValidationTool
{
    public static void Validate(IValidator validator, object entity)
    {
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(entity);
        ValidationContext<object> context = new(entity);
        var result = validator.Validate(context);
        if (!result.IsValid)
            throw new ValidationException(result.Errors);
    }

    public static async Task ValidateAsync<T>(
        IValidator<T> validator, T entity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(entity);

        var result = await validator.ValidateAsync(new ValidationContext<T>(entity), cancellationToken);
        if (!result.IsValid)
            throw new ValidationException(result.Errors);
    }
}
