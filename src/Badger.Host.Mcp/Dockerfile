FROM mcr.microsoft.com/dotnet/sdk:11.0.101-resolute-aot@sha256:547160aa4fcc8db1102b1e06d5765411a8b17ebc889db25da513428ad74b3bb7 AS build

WORKDIR /source

ARG TARGETARCH

COPY .editorconfig Directory.Build.props Directory.Packages.props NuGet.Config global.json ./
COPY src/Directory.Build.props src/
COPY src/Badger.Common/Badger.Common.csproj src/Badger.Common/
COPY src/Badger.Core/Badger.Core.csproj src/Badger.Core/
COPY src/Badger.Adapters.Aws/Badger.Adapters.Aws.csproj src/Badger.Adapters.Aws/
COPY src/Badger.Adapters.Cassie/Badger.Adapters.Cassie.csproj src/Badger.Adapters.Cassie/
COPY src/Badger.Adapters.Fitz/Badger.Adapters.Fitz.csproj src/Badger.Adapters.Fitz/
COPY src/Badger.Host/Badger.Host.csproj src/Badger.Host/
COPY src/Badger.Host.Web/Badger.Host.Web.csproj src/Badger.Host.Web/
COPY src/Badger.Host.Mcp/Badger.Host.Mcp.csproj src/Badger.Host.Mcp/

ARG GITHUB_ACTOR
RUN --mount=type=secret,id=github_token,required=true \
    GITHUB_ACTOR="$GITHUB_ACTOR" \
    GITHUB_TOKEN="$(cat /run/secrets/github_token)" \
    sh -c 'case "$TARGETARCH" in \
      amd64) compliance_rid=linux-x64 ;; \
      arm64) compliance_rid=linux-arm64 ;; \
      *) echo "Unsupported target architecture: $TARGETARCH" >&2; exit 1 ;; \
    esac; \
    dotnet restore src/Badger.Host.Mcp/Badger.Host.Mcp.csproj \
      --runtime "$compliance_rid" \
      --force-evaluate \
      /p:PublishAot=true'

COPY src/ src/

RUN case "$TARGETARCH" in \
      amd64) compliance_rid=linux-x64 ;; \
      arm64) compliance_rid=linux-arm64 ;; \
      *) echo "Unsupported target architecture: $TARGETARCH" >&2; exit 1 ;; \
    esac; \
    dotnet publish src/Badger.Host.Mcp/Badger.Host.Mcp.csproj \
      --configuration Release \
      --no-restore \
      --runtime "$compliance_rid" \
      --self-contained true \
      --output /app/publish \
      /p:PublishAot=true

FROM mcr.microsoft.com/dotnet/runtime-deps:11.0.0-resolute-chiseled-extra@sha256:661d3e8cfdab9503453095a5b53b17f63402400266c0e0f6f2d1b1192e6da5c9 AS runtime

WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_EnableDiagnostics=0

COPY --from=build --chown=$APP_UID:$APP_UID /app/publish ./

USER $APP_UID

EXPOSE 8080

ENTRYPOINT ["./Badger.Host.Mcp"]
