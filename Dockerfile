# ---------- Etapa 1: build ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /app

# Copia só o .csproj primeiro para aproveitar o cache do restore
COPY src/TicketFlowApi.csproj src/
RUN dotnet restore src/TicketFlowApi.csproj

# Copia o resto do código e publica
COPY src/ src/
RUN dotnet publish src/TicketFlowApi.csproj -c Release -o /out --no-restore

# ---------- Etapa 2: runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

COPY --from=build /out .

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "TicketFlowApi.dll"]
