# Build from the repo root:
#   docker buildx build --platform linux/amd64 -f src/ElectronicLibrary.Api/Dockerfile -t <acr>.azurecr.io/elib-api:<tag> .
#
# The build stage runs on the machine's own architecture and cross-publishes for the target one (-a $TARGETARCH),
# so an amd64 image builds natively on an Apple Silicon Mac instead of under emulation.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src
COPY . .
RUN dotnet publish src/ElectronicLibrary.Api/ElectronicLibrary.Api.csproj -c Release -a $TARGETARCH --no-self-contained -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# The aspnet image listens on 8080 (ASPNETCORE_HTTP_PORTS) and runs as the non-root "app" user.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "ElectronicLibrary.Api.dll"]
