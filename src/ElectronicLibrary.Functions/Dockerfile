# Build from the repo root:
#   docker buildx build --platform linux/amd64 -f src/ElectronicLibrary.Functions/Dockerfile -t <acr>.azurecr.io/elib-functions:<tag> .
#
# Cross-published like the API image (see src/ElectronicLibrary.Api/Dockerfile). The publish output includes the
# Linux natives for PDF rendering (PDFium, SkiaSharp), so the base image needs nothing extra.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src
COPY . .
RUN dotnet publish src/ElectronicLibrary.Functions/ElectronicLibrary.Functions.csproj -c Release -a $TARGETARCH --no-self-contained -o /home/site/wwwroot

FROM mcr.microsoft.com/azure-functions/dotnet-isolated:4-dotnet-isolated10.0
ENV AzureWebJobsScriptRoot=/home/site/wwwroot \
    AzureFunctionsJobHost__Logging__Console__IsEnabled=true
COPY --from=build /home/site/wwwroot /home/site/wwwroot
