# Packages which cannot be upgraded until further notice

> All NuGet package versions are declared centrally in [Directory.Packages.props](./Directory.Packages.props)
> (NuGet central package management). Projects reference packages without a `Version`, so this file records
> the *reason* when a version there must not be bumped.

## NetTopologySuite

Current version used: `1.15.3`

Reason for staying at this version: This package introduces breakging changes that have flow-on effects to the Maestro API. In particular we expose geometry interfaces from this library that have been removed in 2.0.0
