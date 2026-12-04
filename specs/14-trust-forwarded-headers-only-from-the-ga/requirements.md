# Requirements

- REQ-1 (event): When a request comes from a peer inside a trusted proxy network and carries an X-Forwarded-For header, the TSQR API defaults shall use the forwarded client IP as the rate limiter partition key.
- REQ-2 (unwanted): If a request comes from a peer outside every trusted proxy network, then the TSQR API defaults shall ignore the X-Forwarded-For header and partition the rate limiter by the IP of the peer.
- REQ-3 (state): While no trusted proxy network is configured, the TSQR API defaults shall trust no peer, including loopback, for forwarded headers.
- REQ-4 (optional): Where the configuration key ForwardedHeaders:TrustedNetworks is set, the TSQR API defaults shall trust the networks in that value in addition to the networks in the TrustedProxyNetworks option.
- REQ-5 (unwanted): If a trusted proxy network value is not a valid CIDR network, then the TSQR API defaults shall stop startup with an InvalidOperationException that names the value.
- REQ-6 (ubiquitous): The TSQR API defaults shall apply the forwarded headers middleware before the rate limiter.
