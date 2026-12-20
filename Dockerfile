FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/MakePredictions.Web/MakePredictions.Web.csproj src/MakePredictions.Web/
RUN dotnet restore src/MakePredictions.Web/MakePredictions.Web.csproj
COPY . .
WORKDIR /src/src/MakePredictions.Web
RUN dotnet publish MakePredictions.Web.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    Database__Provider=Postgres \
    Storage__UploadsPath=/data/uploads
RUN mkdir -p /data/uploads
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["dotnet", "MakePredictions.Web.dll"]
