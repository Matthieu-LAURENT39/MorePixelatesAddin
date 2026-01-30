PROJECT := "MorePixelates/MorePixelates.csproj"

build:
    @dotnet build {{ PROJECT }}

clean:
    @dotnet clean {{ PROJECT }}
    @dotnet clean Pinta

# Runs Pinta with the plugin injected
run: build
    # Make sure Pinta has been built
    @dotnet build Pinta/Pinta
    # Inject the plugin's DLL
    @cp MorePixelates/bin/Debug/net8.0/MorePixelates.dll Pinta/build/bin/
    # Run Pinta
    @dotnet run --project Pinta/Pinta

default: build
