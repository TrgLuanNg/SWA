# Stage 1: Build .NET Application
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY PaymentService.csproj ./
COPY Domain/PaymentService.Domain.csproj Domain/
COPY Application/PaymentService.Application.csproj Application/
COPY Infrastructure/PaymentService.Infrastructure.csproj Infrastructure/
RUN dotnet restore PaymentService.csproj

COPY . ./
RUN dotnet publish PaymentService.csproj -c Release -o /app/publish /p:UseAppHost=false

# Stage 2: Runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=build /app/publish .

EXPOSE 5300
ENV ASPNETCORE_URLS=http://+:5300
ENV ASPNETCORE_ENVIRONMENT=Production

ENTRYPOINT ["dotnet", "PaymentService.dll"]
