FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/DataLens.Domain/DataLens.Domain.csproj src/DataLens.Domain/
COPY src/DataLens.Application/DataLens.Application.csproj src/DataLens.Application/
COPY src/DataLens.Infrastructure/DataLens.Infrastructure.csproj src/DataLens.Infrastructure/
COPY src/DataLens.Worker/DataLens.Worker.csproj src/DataLens.Worker/
RUN dotnet restore src/DataLens.Worker/DataLens.Worker.csproj
COPY src/ src/
RUN dotnet publish src/DataLens.Worker/DataLens.Worker.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
RUN mkdir -p /app/storage
ENTRYPOINT ["dotnet", "DataLens.Worker.dll"]
