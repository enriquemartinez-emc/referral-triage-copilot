FROM node:24-alpine AS web
WORKDIR /web
COPY src/web/package.json src/web/package-lock.json ./
RUN npm ci
COPY src/web ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS embedding-model
COPY scripts/get-embedding-model.sh /
RUN /get-embedding-model.sh /model

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS source
WORKDIR /repo
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Triage.Core src/Triage.Core
COPY src/Triage.ServiceDefaults src/Triage.ServiceDefaults
COPY data data

FROM source AS build-mcp
COPY src/Triage.ClinicalMcp src/Triage.ClinicalMcp
RUN dotnet publish src/Triage.ClinicalMcp -c Release -o /app

FROM source AS build-app
COPY src/Triage.Api src/Triage.Api
COPY recordings recordings
RUN dotnet publish src/Triage.Api -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS clinical-mcp
WORKDIR /app
COPY --from=embedding-model /model /model
COPY --from=build-mcp /app ./
ENV Guidelines__ModelDirectory=/model
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Triage.ClinicalMcp.dll"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS app
WORKDIR /app
COPY --from=build-app /app ./
COPY --from=web /web/dist ./wwwroot
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Triage.Api.dll"]
