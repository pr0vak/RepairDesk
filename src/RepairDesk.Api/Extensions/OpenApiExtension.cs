using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;

namespace RepairDesk.Api.Extensions;

public static class OpenApiExtension
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddOpenApiConfiguration()
        {
            services.AddOpenApi(options =>
            {
                options.AddDocumentTransformer((document, context, ct) =>
                {
                    document.Components ??= new OpenApiComponents();
                    document.Components.SecuritySchemes ??=
                        new Dictionary<string, IOpenApiSecurityScheme>();

                    document.Components.SecuritySchemes["Bearer"] =
                        new OpenApiSecurityScheme
                        {
                            Type = SecuritySchemeType.Http,
                            Scheme = "bearer",
                            BearerFormat = "JWT",
                            Description = "Введите JWT-токен"
                        };

                    return Task.CompletedTask;
                });

                options.AddOperationTransformer((operation, context, ct) =>
                {
                    var metadata = context.Description
                        .ActionDescriptor.EndpointMetadata;

                    var requiresAuthorization =
                        metadata.OfType<IAuthorizeData>().Any();

                    var allowsAnonymous =
                        metadata.OfType<IAllowAnonymous>().Any();

                    if (!requiresAuthorization || allowsAnonymous)
                        return Task.CompletedTask;

                    operation.Security ??= [];

                    operation.Security.Add(new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference(
                            "Bearer", context.Document)] = []
                    });

                    return Task.CompletedTask;
                });
            });

            return services;
        }
    }
}