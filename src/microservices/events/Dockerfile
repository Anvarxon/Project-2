FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["CinemaAbyss.Events.csproj", "./"]
COPY ["NuGet.config", "./"]
COPY ["packages/", "./packages/"]
RUN dotnet restore "CinemaAbyss.Events.csproj" --configfile NuGet.config --ignore-failed-sources

COPY . .
RUN dotnet publish "CinemaAbyss.Events.csproj" -c Release -o /app/publish /p:UseAppHost=false --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8082
EXPOSE 8082

ENTRYPOINT ["dotnet", "CinemaAbyss.Events.dll"]
