# syntax=docker/dockerfile:1

# ---- Stage 1: build Tailwind CSS ----------------------------------------------
# site.css is git-ignored, so it must be compiled inside the image. Tailwind's
# @source globs in frontend/src/input.css scan ../../backend/**/*.cshtml, so the
# backend sources must be present at the same relative layout during the build.
FROM node:20-alpine AS css
WORKDIR /src
COPY frontend/package.json frontend/package-lock.json ./frontend/
RUN cd frontend && npm ci
COPY frontend ./frontend
COPY backend ./backend
RUN cd frontend && npm run build:css   # -> /src/backend/wwwroot/css/site.css

# ---- Stage 2: publish the .NET app --------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Restore first (cached unless the project file changes).
COPY backend/Wavelengths.csproj ./backend/
RUN dotnet restore backend/Wavelengths.csproj
# Copy the rest of the source, then drop in the compiled CSS before publishing
# so it gets bundled into wwwroot.
COPY backend ./backend
COPY --from=css /src/backend/wwwroot/css/site.css ./backend/wwwroot/css/site.css
RUN dotnet publish backend/Wavelengths.csproj -c Release -o /app/publish --no-restore

# ---- Stage 3: runtime image ---------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./
# Render injects PORT (default 10000) and the app binds to it via Program.cs;
# this default keeps the image runnable on its own too.
ENV ASPNETCORE_HTTP_PORTS=10000
EXPOSE 10000
ENTRYPOINT ["dotnet", "Wavelengths.dll"]
