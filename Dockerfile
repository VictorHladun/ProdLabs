FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY PhotoLab.sln .
COPY src/PhotoLab/PhotoLab.csproj src/PhotoLab/
COPY tests/PhotoLab.Tests/PhotoLab.Tests.csproj tests/PhotoLab.Tests/
RUN dotnet restore PhotoLab.sln
COPY . .
RUN dotnet publish src/PhotoLab/PhotoLab.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
# NOTE: runs as root (Trivy misconfiguration finding DS002). Fix for the report: add "USER $APP_UID".
ENTRYPOINT ["dotnet", "PhotoLab.dll"]
