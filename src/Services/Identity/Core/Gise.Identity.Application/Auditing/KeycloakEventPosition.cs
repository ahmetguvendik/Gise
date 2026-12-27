namespace Gise.Identity.Application.Auditing;

// Aynı milisaniyedeki olay atlanmasın, iki kez de yazılmasın diye kimlikler tutulur.
public sealed record KeycloakEventPosition(long Time, IReadOnlySet<string> IdsAtTime);
