# Requirements

- REQ-1 (ubiquitous): The TSQR API defaults shall answer GET on the health path with HTTP 200 without running any registered health check.
- REQ-2 (unwanted): If the database health check is unhealthy, then the TSQR API defaults shall answer GET on the health path with HTTP 200.
- REQ-3 (unwanted): If the database health check is unhealthy, then the TSQR API defaults shall answer GET on the readiness path with HTTP 503.
- REQ-4 (state): While every health check tagged ready is healthy, the TSQR API defaults shall answer GET on the readiness path with HTTP 200.
- REQ-5 (ubiquitous): The TSQR API defaults shall serve the health path and the readiness path to anonymous callers.
