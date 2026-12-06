# syntax=docker/dockerfile:1

# Build stage (.NET 8 SDK)
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY StudentFeeLedger.sln ./
COPY src/StudentFeeLedger.Api/StudentFeeLedger.Api.csproj src/StudentFeeLedger.Api/
COPY src/StudentFeeLedger.Application/StudentFeeLedger.Application.csproj src/StudentFeeLedger.Application/
COPY src/StudentFeeLedger.Domain/StudentFeeLedger.Domain.csproj src/StudentFeeLedger.Domain/
COPY src/StudentFeeLedger.Infrastructure/StudentFeeLedger.Infrastructure.csproj src/StudentFeeLedger.Infrastructure/
RUN dotnet restore StudentFeeLedger.sln
COPY . .
RUN dotnet publish src/StudentFeeLedger.Api/StudentFeeLedger.Api.csproj -c Release -o /app/publish --no-restore

# Runtime stage (ASP.NET Core runtime only, no SDK)
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
# The brief requires the backend on port 8080.
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "StudentFeeLedger.Api.dll"]
