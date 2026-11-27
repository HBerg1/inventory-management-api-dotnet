using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace StockApi.Common;

public static class OpenApiSecurity
{
    private const string SchemeName = "Bearer";

    /// <summary>Déclare le schéma JWT Bearer et ne l'exige que sur les routes protégées.</summary>
    public static OpenApiOptions AddBearerSecurity(this OpenApiOptions options)
    {
        options.AddDocumentTransformer((document, _, _) =>
        {
            document.AddComponent(SchemeName, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
            });
            return Task.CompletedTask;
        });

        options.AddOperationTransformer((operation, context, _) =>
        {
            var protectedRoute = context.Description.ActionDescriptor.EndpointMetadata.OfType<IAuthorizeData>().Any();
            if (protectedRoute)
            {
                operation.Security =
                [
                    new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(SchemeName, context.Document)] = [] },
                ];
            }

            return Task.CompletedTask;
        });

        return options;
    }
}