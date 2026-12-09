# Packages which cannot be upgraded until further notice

## NetTopologySuite

Current version used: `1.15.3`

Reason for staying at this version: This package introduces breakging changes that have flow-on effects to the Maestro API. In particular we expose geometry interfaces from this library that have been removed in 2.0.0
