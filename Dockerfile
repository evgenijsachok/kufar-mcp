FROM mcr.microsoft.com/dotnet/sdk:9.0 \
    AS build
WORKDIR /source
COPY . .
RUN dotnet restore
RUN dotnet publish $(ls *.sln | head -n 1) -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:9.0
WORKDIR /app
COPY --from=build /app .
ENV PORT=8080
EXPOSE $PORT
ENTRYPOINT ["dotnet", "KufarMcp.dll"]

