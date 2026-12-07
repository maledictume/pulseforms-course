FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG SERVICE=Api
WORKDIR /src
COPY Directory.Build.props global.json ./
COPY src/ ./src/
RUN dotnet restore --locked-mode src/PulseForms.${SERVICE}/PulseForms.${SERVICE}.csproj
RUN dotnet publish src/PulseForms.${SERVICE}/PulseForms.${SERVICE}.csproj -c Release --no-restore -o /app /p:UseAppHost=false
FROM mcr.microsoft.com/dotnet/aspnet:10.0
RUN find /etc/apt/sources.list.d -type f -exec sed -i 's|http://|https://|g' {} + \
    && apt-get -o Acquire::ForceIPv4=true update && apt-get -o Acquire::ForceIPv4=true install -y --no-install-recommends libgssapi-krb5-2 && rm -rf /var/lib/apt/lists/*
ARG SERVICE=Api
ENV ASPNETCORE_URLS=http://0.0.0.0:80 SERVICE_DLL=PulseForms.${SERVICE}.dll
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 80
ENTRYPOINT ["/bin/sh", "-c", "exec dotnet \"$SERVICE_DLL\""]
