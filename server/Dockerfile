# Imagen del API (ADR-002: Vercel Container runtime; plan B Render/Azure). Ver docs/operaciones.md.
# Se construye desde la raíz del repo:
#   docker build -f server/Dockerfile --build-arg RELEASE_SHA=$(git rev-parse HEAD) -t celd-api .
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY global.json ./
COPY server/Celd.Api/Celd.Api.csproj server/Celd.Api/
RUN dotnet restore server/Celd.Api/Celd.Api.csproj
COPY server/ server/
RUN dotnet publish server/Celd.Api/Celd.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .

# AC-15 / NFR-DEP-001: el commit exacto queda dentro de la imagen y se ve en GET /api/version.
ARG RELEASE_SHA=dev
ENV Release__Sha=$RELEASE_SHA
ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_HTTP_PORTS=8080
# La plataforma termina HTTPS y reenvía X-Forwarded-Proto; así el API sabe que fue HTTPS (HSTS).
# Solo es seguro porque el contenedor no se expone directo a internet, solo detrás del proxy.
ENV ASPNETCORE_FORWARDEDHEADERS_ENABLED=true
EXPOSE 8080

# Hardening: el proceso no corre como root (usuario sin privilegios que trae la imagen de .NET 8).
USER $APP_UID

# ConnectionStrings__Celd y Seed__* llegan como variables de entorno del host; nunca en la imagen.
ENTRYPOINT ["dotnet", "Celd.Api.dll"]
