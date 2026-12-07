using FluentValidation;
using PrintLib.Domain.Library;

namespace PrintLib.Application.Library;

public sealed record UpdateFileRequest(
    string Name,
    string? Description,
    string? Notes,
    Guid? CategoryId,
    IReadOnlyList<string>? Tags,
    IReadOnlyList<ExternalLink>? Links,
    PrintSettings? PrintSettings);

public sealed record MoveFileRequest(string? Folder, string FileName);

public sealed record CategoryRequest(string Name);

public sealed class UpdateFileValidator : AbstractValidator<UpdateFileRequest>
{
    public UpdateFileValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(200);
        RuleFor(r => r.Description).MaximumLength(10_000);
        RuleFor(r => r.Notes).MaximumLength(10_000);
        RuleFor(r => r.Tags).Must(t => t is null || t.Count <= 30).WithMessage("Höchstens 30 Tags.");
        RuleForEach(r => r.Tags).NotEmpty().MaximumLength(50);
        RuleFor(r => r.Links).Must(l => l is null || l.Count <= 20).WithMessage("Höchstens 20 Links.");
        RuleForEach(r => r.Links).ChildRules(link =>
        {
            link.RuleFor(l => l.Title).NotNull().MaximumLength(200);

            // Only web addresses: a "javascript:" link would run in the application.
            link.RuleFor(l => l.Url).NotEmpty().MaximumLength(2000)
                .Must(url => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
                .WithMessage("Links müssen mit http:// oder https:// beginnen.");
        });
        RuleFor(r => r.PrintSettings!.LayerHeightMm).InclusiveBetween(0.01, 5).When(r => r.PrintSettings is not null);
        RuleFor(r => r.PrintSettings!.InfillPercent).InclusiveBetween(0, 100).When(r => r.PrintSettings is not null);
        RuleFor(r => r.PrintSettings!.NozzleDiameterMm).InclusiveBetween(0.05, 5).When(r => r.PrintSettings is not null);
        RuleFor(r => r.PrintSettings!.WallLoops).InclusiveBetween(0, 100).When(r => r.PrintSettings is not null);
        RuleFor(r => r.PrintSettings!.Material).MaximumLength(100).When(r => r.PrintSettings is not null);
        RuleFor(r => r.PrintSettings!.Printer).MaximumLength(100).When(r => r.PrintSettings is not null);
    }
}

public sealed class CategoryValidator : AbstractValidator<CategoryRequest>
{
    public CategoryValidator() => RuleFor(r => r.Name).NotEmpty().MaximumLength(100);
}
