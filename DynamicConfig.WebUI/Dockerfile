
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy csproj and restore as distinct layers
COPY *.sln .
COPY DynamicConfig.Library/*.csproj DynamicConfig.Library/
COPY DynamicConfig.WebUI/*.csproj DynamicConfig.WebUI/
COPY tests/DynamicConfig.Tests/*.csproj tests/DynamicConfig.Tests/

RUN dotnet restore --no-cache

# Copy everything else
COPY . .

# Publish the WebUI project
RUN dotnet publish DynamicConfig.WebUI/DynamicConfig.WebUI.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:80
EXPOSE 80
ENTRYPOINT ["dotnet", "DynamicConfig.WebUI.dll"]
