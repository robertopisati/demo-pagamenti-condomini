FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY LICENSE .
COPY src/ src/

FROM build AS publish-validation
RUN dotnet publish src/DocumentValidationSimulator -c Release -o /publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS validation
WORKDIR /app
COPY src/ThirdParty/ ThirdParty/
COPY --from=publish-validation /publish/ ./
USER $APP_UID
ENTRYPOINT ["dotnet", "DocumentValidationSimulator.dll"]

FROM build AS publish-web
RUN dotnet publish src/CondoPaymentManager.Api -c Release -o /publish

FROM build AS publish-worker
RUN dotnet publish src/CondoPaymentManager.Worker -c Release -o /publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS web
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=publish-web /publish/ ./
COPY LICENSE .
COPY src/ThirdParty/ ThirdParty/
USER $APP_UID
ENTRYPOINT ["dotnet", "CondoPaymentManager.Api.dll"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS worker
WORKDIR /app
COPY --from=publish-worker /publish/ ./
COPY LICENSE .
COPY src/ThirdParty/ ThirdParty/
USER $APP_UID
ENTRYPOINT ["dotnet", "CondoPaymentManager.Worker.dll"]
