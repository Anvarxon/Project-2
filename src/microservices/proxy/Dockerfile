FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["CinemaAbyss.Proxy.csproj", "./"]
RUN dotnet restore "CinemaAbyss.Proxy.csproj" --ignore-failed-sources

COPY . .
RUN dotnet publish "CinemaAbyss.Proxy.csproj" -c Release -o /app/publish /p:UseAppHost=false --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8000
EXPOSE 8000

ENTRYPOINT ["dotnet", "CinemaAbyss.Proxy.dll"]
