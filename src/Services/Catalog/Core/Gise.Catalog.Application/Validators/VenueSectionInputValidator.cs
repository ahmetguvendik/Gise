using FluentValidation;
using Gise.Catalog.Application.Features.Commands.Venue.Request;

namespace Gise.Catalog.Application.Validators;

// Tek bir bölüm ve sıraları; mekân oluşturma ve düzen güncelleme aynı kuralları kullanır.
public sealed class VenueSectionInputValidator : AbstractValidator<VenueSectionInput>
{
    public VenueSectionInputValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(s => s.Name)
            .NotEmpty().WithMessage("Bölüm adı gereklidir.")
            .MaximumLength(100).WithMessage("Bölüm adı en fazla 100 karakter olabilir.");

        RuleFor(s => s.Zone).IsInEnum().WithMessage("Geçersiz bölüm yeri.");

        // Zemin kat 0; balkon ve üst tribünler için en çok iki kat daha.
        RuleFor(s => s.Level).InclusiveBetween(0, 2).WithMessage("Kat 0 (zemin) ile 2 arasında olmalıdır.");

        RuleFor(s => s.Rows)
            .NotEmpty().WithMessage("Her bölümde en az bir sıra olmalıdır.")
            .Must(rows => rows.Select(r => (r.Row ?? string.Empty).Trim().ToLowerInvariant()).Distinct().Count() == rows.Count)
            .WithMessage("Bir bölümde aynı sıra iki kez tanımlanamaz.");

        // Koleksiyonda Stop "ilk hatalı elemanda dur" demek; her sıranın hatası görünsün.
        RuleForEach(s => s.Rows).Cascade(CascadeMode.Continue).ChildRules(row =>
        {
            row.RuleFor(r => r.Row)
                .NotEmpty().WithMessage("Sıra adı gereklidir.")
                .MaximumLength(10).WithMessage("Sıra adı en fazla 10 karakter olabilir.");

            row.RuleFor(r => r.SeatCount)
                .InclusiveBetween(1, 100)
                .WithMessage("Bir sırada 1 ile 100 arasında koltuk olabilir.");
        });
    }
}

public static class VenueLayoutRuleExtensions
{
    // Bölüm listesinin bütünü: en az bir bölüm, tekrarsız adlar, mekân başına koltuk sınırı.
    public static IRuleBuilderOptions<T, List<VenueSectionInput>> ValidVenueLayout<T>(
        this IRuleBuilder<T, List<VenueSectionInput>> rule)
    {
        return rule
            .NotEmpty().WithMessage("En az bir bölüm eklenmelidir.")
            .Must(sections => sections.Select(s => (s.Name ?? string.Empty).Trim().ToLowerInvariant()).Distinct().Count() == sections.Count)
            .WithMessage("Bölüm adları tekrar edemez.")
            .Must(sections => sections.Sum(s => s.Rows?.Sum(r => r.SeatCount) ?? 0) <= 5000)
            .WithMessage("Bir mekânda en fazla 5000 koltuk olabilir.");
    }
}
