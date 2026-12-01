namespace NovaBank.Api.Extensions;

public static class SwaggerExtensions
{
    public static IServiceCollection AddApiDocumentation(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen();

        return services;
    }

    public static WebApplication UseApiDocumentation(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())  //microsoft kullanım şekli
        {
            app.UseSwagger();
            // Swagger'dan gönderilen istekler de CSRF başlığını taşısın.
            app.UseSwaggerUI(options => options.UseRequestInterceptor(
                "(request) => { request.headers['X-NovaBank-Csrf'] = '1'; return request; }"));
        }

        return app;
    }
}
