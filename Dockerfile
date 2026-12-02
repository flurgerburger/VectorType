# Stage 1: Build and publish the Blazor WebAssembly app
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BASE_HREF=/
WORKDIR /src

COPY VectorType.csproj ./
RUN dotnet restore VectorType.csproj

COPY . ./
RUN dotnet publish VectorType.csproj -c Release -o /out \
    && if [ "$BASE_HREF" != "/" ]; then \
         sed -i "s|<base href=\"/\" />|<base href=\"${BASE_HREF}\" />|g" /out/wwwroot/index.html; \
       fi

# Stage 2: Serve static files with Nginx (configured for Railway's $PORT)
FROM nginx:alpine AS runtime
WORKDIR /usr/share/nginx/html

# Remove default nginx static content and config
RUN rm -rf ./* /etc/nginx/conf.d/default.conf

# Copy published Blazor WebAssembly static assets
COPY --from=build /out/wwwroot ./

# Copy custom nginx config template
COPY nginx.conf /etc/nginx/conf.d/default.conf.template

# Railway injects PORT at runtime; default to 8080 for local runs
ENV PORT=8080
EXPOSE 8080

CMD ["sh", "-c", "sed \"s/__PORT__/${PORT:-8080}/g\" /etc/nginx/conf.d/default.conf.template > /etc/nginx/conf.d/default.conf && exec nginx -g 'daemon off;'"]
