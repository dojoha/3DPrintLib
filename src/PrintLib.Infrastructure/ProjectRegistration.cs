using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using PrintLib.Application.Projects;
using PrintLib.Infrastructure.Persistence;

namespace PrintLib.Infrastructure;

internal static class ProjectRegistration
{
    public static void AddProjects(this IServiceCollection services)
    {
        services.AddScoped<IProjectRepository, ProjectRepository>();
        services.AddSingleton<IValidator<CreateProjectRequest>, CreateProjectValidator>();
        services.AddSingleton<IValidator<UpdateProjectRequest>, UpdateProjectValidator>();
        services.AddScoped<ProjectService>();
    }
}
