# API Kineline (ASP.NET Core 10) : compilation puis image d'exécution légère.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Kineline.Api.csproj ./
RUN dotnet restore
COPY . ./
RUN dotnet publish -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
# Fuseau horaire Europe/Brussels (séances, statistiques) : données tz incluses dans l'image.
ENV ASPNETCORE_URLS=http://+:8080 \
    TZ=Europe/Brussels
COPY --from=build /app ./
EXPOSE 8080
ENTRYPOINT ["dotnet", "Kineline.Api.dll"]
