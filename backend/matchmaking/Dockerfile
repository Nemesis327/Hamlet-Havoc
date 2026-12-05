# ---- build : SDK .NET 10 -----------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Matchmaking.csproj ./
RUN dotnet restore
COPY . .
RUN dotnet publish Matchmaking.csproj -c Release -o /app --no-restore

# ---- exécution : runtime ASP.NET seul, utilisateur non root ------------------
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8081 \
    DOTNET_gcServer=0 \
    TZ=Europe/Paris
EXPOSE 8081
USER $APP_UID
ENTRYPOINT ["dotnet", "Matchmaking.dll"]
