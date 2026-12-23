FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/DataLens.Domain/DataLens.Domain.csproj src/DataLens.Domain/
COPY src/DataLens.Application/DataLens.Application.csproj src/DataLens.Application/
COPY src/DataLens.Infrastructure/DataLens.Infrastructure.csproj src/DataLens.Infrastructure/
COPY src/DataLens.Api/DataLens.Api.csproj src/DataLens.Api/
RUN dotnet restore src/DataLens.Api/DataLens.Api.csproj
COPY src/ src/
RUN dotnet publish src/DataLens.Api/DataLens.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
RUN mkdir -p /app/storage
EXPOSE 5000
ENTRYPOINT ["dotnet", "DataLens.Api.dll"]
