# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution-level MSBuild & NuGet configuration
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/ManagerAttendance/ManagerAttendance.csproj src/ManagerAttendance/

RUN dotnet restore src/ManagerAttendance/ManagerAttendance.csproj

# Copy API source code and publish
COPY src/ManagerAttendance/ src/ManagerAttendance/
RUN dotnet publish src/ManagerAttendance/ManagerAttendance.csproj -c Release -o /app/publish --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl fontconfig fonts-dejavu-core \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:5000
EXPOSE 5000

HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
    CMD curl -f http://localhost:5000/health || exit 1

ENTRYPOINT ["dotnet", "ManagerAttendance.dll"]
