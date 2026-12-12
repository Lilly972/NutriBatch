var builder = DistributedApplication.CreateBuilder(args);

var database = builder.AddSqlServer("sql")
    .WithDataVolume()
    .AddDatabase("nutribatch");

var keycloak = builder.AddKeycloak("keycloak", 8090)
    .WithDataVolume()
    .WithEnvironment("QUARKUS_HTTP_LIMITS_MAX_HEADER_SIZE", "32k")
    .WithRealmImport(Path.Combine(builder.AppHostDirectory, "Keycloak"));

var api = builder.AddProject<Projects.MyApp_ApiService>("apiservice")
    .WithReference(database)
    .WaitFor(database)
    .WaitFor(keycloak);

builder.AddProject<Projects.MyApp_Web>("webfrontend", launchProfileName: "https")
    .WithReference(api)
    .WithEnvironment("Api__HubUrl", api.GetEndpoint("https"))
    .WaitFor(api)
    .WaitFor(keycloak);

builder.Build().Run();
