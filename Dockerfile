# Stage 1: Build and publish the ASP.NET Core host + Blazor WebAssembly app
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG BASE_HREF=/
WORKDIR /src

COPY VectorType.csproj ./
COPY Server/VectorType.Server.csproj Server/
RUN dotnet restore Server/VectorType.Server.csproj

COPY . ./
RUN dotnet publish Server/VectorType.Server.csproj -c Release -o /app/publish --no-restore \
    && if [ "$BASE_HREF" != "/" ]; then \
         sed -i "s|<base href=\"/\" />|<base href=\"${BASE_HREF}\" />|g" /app/publish/wwwroot/index.html; \
       fi

# Stage 2: Run ASP.NET Core server (configured for Railway's $PORT)
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish ./

ENV PORT=8080
EXPOSE 8080

CMD ["dotnet", "VectorType.Server.dll"]
