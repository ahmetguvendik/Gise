# Build context: repo kökü.

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
# Healthcheck için curl; PDF için Türkçe karakterli yazı tipi.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl fonts-dejavu-core \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
USER $APP_UID
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props Directory.Packages.props ./
COPY src/Shared/ src/Shared/
COPY src/Services/Ticket/ src/Services/Ticket/
COPY src/Workers/Ticket/Gise.Ticket.CommandWorker/ src/Workers/Ticket/Gise.Ticket.CommandWorker/
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet publish src/Workers/Ticket/Gise.Ticket.CommandWorker/Gise.Ticket.CommandWorker.csproj -c Release -o /app/publish

FROM base AS final
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Gise.Ticket.CommandWorker.dll"]
