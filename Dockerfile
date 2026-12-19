FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build

WORKDIR /src

COPY . . 

RUN dotnet restore KufarMcp.sln.

RUN dotnet publish -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:9.0

WORKDIR /app

COPY --from=build /out .

EXPOSE 8080

ENV PORT=8080

ENTRYPOINT ["dotnet", "KufarMcp.dlI"]
