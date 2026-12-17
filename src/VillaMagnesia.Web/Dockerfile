FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["src/VillaMagnesia.Domain/VillaMagnesia.Domain.csproj", "src/VillaMagnesia.Domain/"]
COPY ["src/VillaMagnesia.Application/VillaMagnesia.Application.csproj", "src/VillaMagnesia.Application/"]
COPY ["src/VillaMagnesia.Infrastructure/VillaMagnesia.Infrastructure.csproj", "src/VillaMagnesia.Infrastructure/"]
COPY ["src/VillaMagnesia.Web/VillaMagnesia.Web.csproj", "src/VillaMagnesia.Web/"]

RUN dotnet restore "src/VillaMagnesia.Web/VillaMagnesia.Web.csproj"

COPY . .
WORKDIR "/src/src/VillaMagnesia.Web"
RUN dotnet publish "VillaMagnesia.Web.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "VillaMagnesia.Web.dll"]
