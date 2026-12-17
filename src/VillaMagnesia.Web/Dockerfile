# Build aşaması
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY . .
RUN dotnet restore "Villa.csproj"
RUN dotnet publish "Villa.csproj" -c Release -o /app/publish /p:UseAppHost=false

# wwwroot dosyalarını garantiye almak için kopyala (varsa)
RUN mkdir -p /app/publish/wwwroot && \
    if [ -d "src/VillaMagnesia.Web/wwwroot" ]; then cp -r src/VillaMagnesia.Web/wwwroot/* /app/publish/wwwroot/; fi && \
    if [ -d "wwwroot" ]; then cp -r wwwroot/* /app/publish/wwwroot/; fi

# Çalışma aşaması
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "Villa.dll"]
