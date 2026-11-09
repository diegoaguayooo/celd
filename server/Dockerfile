# Imagen del API para el despliegue (ADR-002: Vercel Container runtime; plan B Render/Azure).
# Se construye desde la raíz del repo:  docker build -f server/Dockerfile -t celd-api .
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY server/Celd.Api/Celd.Api.csproj server/Celd.Api/
RUN dotnet restore server/Celd.Api/Celd.Api.csproj
COPY server/ server/
RUN dotnet publish server/Celd.Api/Celd.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
# ConnectionStrings__Celd y Seed__* llegan como variables de entorno del host; nunca en la imagen.
ENTRYPOINT ["dotnet", "Celd.Api.dll"]
