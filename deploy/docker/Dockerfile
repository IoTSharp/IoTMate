FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
RUN apt-get update \
    && apt-get install -y --no-install-recommends clang zlib1g-dev \
    && rm -rf /var/lib/apt/lists/*
COPY . .
# The available .NET 11 container image currently carries 11.0.100 while the
# Windows build host carries 11.0.101. The application target remains net10.0.
RUN sed -i 's/11.0.101/11.0.100/' global.json \
    && dotnet publish src/IoTMate.Portal/IoTMate.Portal.csproj -c Release -r linux-x64 --self-contained true -o /out

FROM mcr.microsoft.com/dotnet/runtime-deps:10.0
WORKDIR /app
COPY --from=build /out/IoTMate.Portal ./IoTMate.Portal
COPY --from=build /out/wwwroot/ ./wwwroot/
EXPOSE 8080
ENTRYPOINT ["/app/IoTMate.Portal"]
