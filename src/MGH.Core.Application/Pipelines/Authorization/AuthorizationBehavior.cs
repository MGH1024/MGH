using MediatR;
using Microsoft.AspNetCore.Http;
using MGH.Core.Infrastructure.Securities.Security.Constants;
using MGH.Core.Infrastructure.Securities.Security.Extensions;
using MGH.Core.CrossCutting.Exceptions.ExceptionTypes;

namespace MGH.Core.Application.Pipelines.Authorization;

public class AuthorizationBehavior<TRequest, TResponse>(IHttpContextAccessor httpContextAccessor)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : class
{
    public async Task<TResponse> Handle(
        TRequest request, 
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var attribute = Attribute.GetCustomAttribute(
            element: typeof(TRequest),
            attributeType: typeof(RolesAttribute)) as RolesAttribute;
        if (attribute == null)
            return await next(cancellationToken);

        var user = httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true)
            throw new AuthorizationException("The user is not authenticated.");

        var roles = attribute.Roles;
        var userRoleClaims = user.ClaimRoles();

        if (userRoleClaims == null || !userRoleClaims.Any())
            throw new AuthorizationException("No role claims found in the token. User cannot be authorized.");

        if (userRoleClaims.Any(userRole =>
                userRole == GeneralOperationClaims.Admin || roles.Contains(userRole)))
            return await next(cancellationToken);
        var userRoles = string.Join(", ", userRoleClaims);
        var requiredRoles = string.Join(", ", roles);
        throw new AuthorizationException(
            $"The user does not have the required role to perform this action. " +
            $"User roles: [{userRoles}]; Required roles: [{requiredRoles}]"
        );
    }

}
