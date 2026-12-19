FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY Backend/Hrms.Api.csproj Backend/
RUN dotnet restore Backend/Hrms.Api.csproj
COPY Backend/ Backend/
RUN dotnet publish Backend/Hrms.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Hrms.Api.dll"]
