# Build context: repo kökü.

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
# Healthcheck için curl.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
USER $APP_UID
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props Directory.Packages.props ./
COPY src/Shared/ src/Shared/
COPY src/Services/Order/ src/Services/Order/
COPY src/Workers/Order/Gise.Order.InboxWorker/ src/Workers/Order/Gise.Order.InboxWorker/
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet publish src/Workers/Order/Gise.Order.InboxWorker/Gise.Order.InboxWorker.csproj -c Release -o /app/publish

FROM base AS final
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Gise.Order.InboxWorker.dll"]
