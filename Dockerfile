FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/CreditProposalService/CreditProposalService.csproj src/CreditProposalService/
RUN dotnet restore src/CreditProposalService/CreditProposalService.csproj
COPY src/ src/
RUN dotnet publish src/CreditProposalService/CreditProposalService.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
RUN mkdir /data && chown app:app /data
COPY --from=build /app .
USER app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "CreditProposalService.dll"]
