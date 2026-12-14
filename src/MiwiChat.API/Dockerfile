FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/MiwiChat.Domain/MiwiChat.Domain.csproj src/MiwiChat.Domain/
COPY src/MiwiChat.Application/MiwiChat.Application.csproj src/MiwiChat.Application/
COPY src/MiwiChat.Infrastructure/MiwiChat.Infrastructure.csproj src/MiwiChat.Infrastructure/
COPY src/MiwiChat.API/MiwiChat.API.csproj src/MiwiChat.API/

RUN dotnet restore src/MiwiChat.API/MiwiChat.API.csproj

COPY src/ src/
RUN dotnet publish src/MiwiChat.API/MiwiChat.API.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
COPY database/ /app/database/

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "MiwiChat.API.dll"]
