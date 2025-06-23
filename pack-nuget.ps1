#!/usr/bin/env pwsh
param(
    [string]$Configuration = "Release",
    [string]$OutputDirectory = "./artifacts/packages",
    [switch]$IncludeSymbols = $true
)

Write-Host "Building and Packing Lucene.Next NuGet Packages" -ForegroundColor Green
Write-Host "  - Lucene.Next: Core functionality with bundled Dummy utilities, Codecs, Analysis, Queries, QueryParser, Misc, Extensions and Snowball (no dependencies)" -ForegroundColor Gray
Write-Host "Configuration: $Configuration" -ForegroundColor Yellow
Write-Host "Output Directory: $OutputDirectory" -ForegroundColor Yellow

# Ensure output directory exists
if (!(Test-Path $OutputDirectory)) {
    New-Item -Path $OutputDirectory -ItemType Directory -Force | Out-Null
}

# Clean previous packages
Write-Host "Cleaning previous packages..." -ForegroundColor Blue
Remove-Item (Join-Path $OutputDirectory "*.nupkg") -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $OutputDirectory "*.snupkg") -Force -ErrorAction SilentlyContinue

# Define the projects to pack (in dependency order)
$Projects = @(
    "Lucene/Lucene.csproj"
)

# Define projects to build (based on what we're packing plus dependencies)
$BuildProjects = @(
    "Dummy/Dummy.csproj",
    "Snowball/Snowball.csproj",
    "Lucene.Codecs/Lucene.Codecs.csproj",
    "Lucene.Analysis/Lucene.Analysis.csproj",
    "Lucene.Queries/Lucene.Queries.csproj",
    "Lucene.QueryParser/Lucene.QueryParser.csproj",
    "Lucene.Misc/Lucene.Misc.csproj",
    "Lucene.Extensions/Lucene.Extensions.csproj",
    "Lucene/Lucene.csproj"
)

# Build solution first
Write-Host "Building individual projects (excluding test projects)..." -ForegroundColor Blue
foreach ($BuildProject in $BuildProjects) {
    Write-Host "Building $BuildProject..." -ForegroundColor Gray
    dotnet build $BuildProject -c $Configuration --nologo --verbosity minimal -p:WarningLevel=0
    if ($LASTEXITCODE -ne 0) {
        Write-Error "Build failed for $BuildProject!"
        exit 1
    }
}

# Pack each project
foreach ($Project in $Projects) {
    Write-Host "Packing $Project..." -ForegroundColor Blue

    $PackArgs = @(
        "pack", $Project,
        "-c", $Configuration,
        "-o", $OutputDirectory,
        "--no-build",
        "--nologo"
    )

    if ($IncludeSymbols) {
        $PackArgs += "--include-symbols"
        $PackArgs += "-p:SymbolPackageFormat=snupkg"
    }

    & dotnet $PackArgs

    if ($LASTEXITCODE -ne 0) {
        Write-Error "Failed to pack $Project"
        exit 1
    }

    # If this is the main Lucene project, modify the package to include Codecs, Dummy, Analysis, Queries, QueryParser, Misc, Extensions and Snowball
    if ($Project -eq "Lucene/Lucene.csproj") {
        Write-Host "Adding Codecs, Dummy, Analysis, Queries, QueryParser, Misc, Extensions and Snowball assemblies to Lucene.Next package..." -ForegroundColor Blue

        # Find the created package
        $packagePath = Get-ChildItem -Path $OutputDirectory -Filter "Lucene.Next.*.nupkg" | Where-Object { $_.Name -notlike "*symbols*" } | Sort-Object LastWriteTime -Descending | Select-Object -First 1

        if ($packagePath) {
            # Extract package
            $tempDir = if ($IsWindows) {
                Join-Path $env:TEMP "lucene-merge"
            } elseif ($env:TMPDIR) {
                Join-Path $env:TMPDIR "lucene-merge"
            } else {
                Join-Path "/tmp" "lucene-merge"
            }
            if (Test-Path $tempDir) { Remove-Item $tempDir -Recurse -Force }
            New-Item -ItemType Directory -Path $tempDir | Out-Null

            Add-Type -AssemblyName System.IO.Compression.FileSystem
            [System.IO.Compression.ZipFile]::ExtractToDirectory($packagePath.FullName, $tempDir)

            # Copy Codecs assemblies
            $codecsLib = Join-Path "Lucene.Codecs" "bin" $Configuration "net11.0" "Lucene.Codecs.dll"
            if (Test-Path $codecsLib) {
                Copy-Item $codecsLib -Destination (Join-Path $tempDir "lib" "net11.0") -Force
                Write-Host "Added Lucene.Codecs.dll to package" -ForegroundColor Green
            }

            # Copy Dummy assemblies
            $dummyLib = Join-Path "Dummy" "bin" $Configuration "net11.0" "Dummy.dll"
            if (Test-Path $dummyLib) {
                Copy-Item $dummyLib -Destination (Join-Path $tempDir "lib" "net11.0") -Force
                Write-Host "Added Dummy.dll to package" -ForegroundColor Green
            }

            # Copy Analysis assemblies
            $analysisLib = Join-Path "Lucene.Analysis" "bin" $Configuration "net11.0" "Lucene.Analysis.dll"
            if (Test-Path $analysisLib) {
                Copy-Item $analysisLib -Destination (Join-Path $tempDir "lib" "net11.0") -Force
                Write-Host "Added Lucene.Analysis.dll to package" -ForegroundColor Green
            }

            # Copy Queries assemblies
            $queriesLib = Join-Path "Lucene.Queries" "bin" $Configuration "net11.0" "Lucene.Queries.dll"
            if (Test-Path $queriesLib) {
                Copy-Item $queriesLib -Destination (Join-Path $tempDir "lib" "net11.0") -Force
                Write-Host "Added Lucene.Queries.dll to package" -ForegroundColor Green
            }

            # Copy QueryParser assemblies
            $queryParserLib = Join-Path "Lucene.QueryParser" "bin" $Configuration "net11.0" "Lucene.QueryParser.dll"
            if (Test-Path $queryParserLib) {
                Copy-Item $queryParserLib -Destination (Join-Path $tempDir "lib" "net11.0") -Force
                Write-Host "Added Lucene.QueryParser.dll to package" -ForegroundColor Green
            }

            # Copy Misc assemblies
            $miscLib = Join-Path "Lucene.Misc" "bin" $Configuration "net11.0" "Lucene.Misc.dll"
            if (Test-Path $miscLib) {
                Copy-Item $miscLib -Destination (Join-Path $tempDir "lib" "net11.0") -Force
                Write-Host "Added Lucene.Misc.dll to package" -ForegroundColor Green
            }

            # Copy Snowball assemblies
            $snowballLib = Join-Path "Snowball" "bin" $Configuration "net11.0" "Snowball.dll"
            if (Test-Path $snowballLib) {
                Copy-Item $snowballLib -Destination (Join-Path $tempDir "lib" "net11.0") -Force
                Write-Host "Added Snowball.dll to package" -ForegroundColor Green
            }

            # Copy Extensions assemblies
            $extsLib = Join-Path "Lucene.Extensions" "bin" $Configuration "net11.0" "Lucene.Extensions.dll"
            if (Test-Path $extsLib) {
                Copy-Item $extsLib -Destination (Join-Path $tempDir "lib" "net11.0") -Force
                Write-Host "Added Lucene.Extensions.dll to package" -ForegroundColor Green
            }

            # Remove Dummy dependency from package metadata
            $nuspecFile = Get-ChildItem -Path $tempDir -Filter "*.nuspec" | Select-Object -First 1
            if ($nuspecFile) {
                Write-Host "Removing bundled dependencies from package metadata..." -ForegroundColor Blue
                [xml]$nuspec = Get-Content $nuspecFile.FullName

                # Remove Dummy dependency if it exists
                $dummyDep = $nuspec.package.metadata.dependencies.group.dependency | Where-Object { $_.id -eq "Lucene.Next.Dummy" }
                if ($dummyDep) {
                    $dummyDep.ParentNode.RemoveChild($dummyDep) | Out-Null
                    Write-Host "Removed Lucene.Next.Dummy dependency from metadata" -ForegroundColor Green
                }

                # Also check for dependencies at the root level (not in a group)
                $rootDummyDep = $nuspec.package.metadata.dependencies.dependency | Where-Object { $_.id -eq "Lucene.Next.Dummy" }
                if ($rootDummyDep) {
                    $rootDummyDep.ParentNode.RemoveChild($rootDummyDep) | Out-Null
                    Write-Host "Removed Lucene.Next.Dummy dependency from root metadata" -ForegroundColor Green
                }

                $nuspec.Save($nuspecFile.FullName)
            }

            # Repack
            Remove-Item $packagePath.FullName -Force
            [System.IO.Compression.ZipFile]::CreateFromDirectory($tempDir, $packagePath.FullName)

            Remove-Item $tempDir -Recurse -Force
            Write-Host "Updated Lucene.Next package with Codecs, Dummy, Analysis, Queries, QueryParser, Misc, Extensions and Snowball" -ForegroundColor Green
        }
    }
}

Write-Host "Packaging completed successfully!" -ForegroundColor Green
Write-Host "Packages created in: $OutputDirectory" -ForegroundColor Yellow

# List created packages
Write-Host "`nCreated packages:" -ForegroundColor Green
Get-ChildItem $OutputDirectory -Filter "*.nupkg" | ForEach-Object {
    Write-Host "  - $($_.Name)" -ForegroundColor White
}

if ($IncludeSymbols) {
    Write-Host "`nSymbol packages:" -ForegroundColor Green
    Get-ChildItem $OutputDirectory -Filter "*.snupkg" | ForEach-Object {
        Write-Host "  - $($_.Name)" -ForegroundColor White
    }
}

Write-Host "`nTo test packages locally, you can:" -ForegroundColor Cyan
Write-Host "1. Add a local package source: dotnet nuget add source $OutputDirectory --name Local" -ForegroundColor Gray
Write-Host "2. Install core package: dotnet add package Lucene.Next --source Local" -ForegroundColor Gray
