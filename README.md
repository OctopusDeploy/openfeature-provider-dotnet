# Octopus Deploy OpenFeature provider for .NET  

The OctopusDeploy .NET [OpenFeature provider](https://openfeature.dev/docs/reference/concepts/provider/)

## About Octopus Deploy 

[Octopus Deploy](https://octopus.com) is a sophisticated, best-of-breed continuous delivery (CD) platform for modern software teams. Octopus offers powerful release orchestration, deployment automation, and runbook automation, while handling the scale, complexity and governance expectations of even the largest organizations with the most complex deployment challenges.

## Supported .NET Versions
This SDK targets netstandard 2.0 for broad compatibility. You can review compatibility [on Microsoft's website](https://learn.microsoft.com/en-us/dotnet/standard/net-standard?tabs=net-standard-2-0).

It also targets .NET 10, where it supports [trimming](https://learn.microsoft.com/en-us/dotnet/core/deploying/trimming/trim-self-contained) and [Native AOT](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/). Apps on .NET 10 or later get this build automatically, and publishing them trimmed or with Native AOT produces no trim or AOT warnings from the provider.

## Getting Started

### Installation

```
dotnet add package OpenFeature  
dotnet add package Octopus.OpenFeature
```

### Usage 

```c#
var clientIdentifier = Environment.GetEnvironmentVariable("Octopus__FeatureFlags__ClientIdentifier");

var provider = new OctopusFeatureProvider(new OctopusFeatureConfiguration(clientIdentifier, new ProductMetadata("MyProductName")));

await OpenFeature.Api.Instance.SetProviderAsync(provider);

var client = OpenFeature.Api.Instance.GetClient();

if (await client.GetBooleanValueAsync("to-the-moon-feature", false))
{
  Console.WriteLine("🚀🚀🚀");
}
```

For information on using the OpenFeature client please refer to the [OpenFeature Documentation](https://docs.openfeature.dev/docs/reference/concepts/evaluation-api/).

### Proxies, enterprise root CAs and other HTTP customisation

If your application can only reach the Octopus Feature Flags service through a proxy, or must trust your organisation's own root CA (for example, behind a TLS-inspection proxy), give the provider an `HttpMessageHandler` configured for that. The provider sends all its requests through the handler, and still sets the server address, client identifier, client headers and request timeout itself.

On .NET 10, use a `SocketsHttpHandler`:

```c#
var enterpriseRootCa = X509CertificateLoader.LoadCertificateFromFile("enterprise-root-ca.cer");

var handler = new SocketsHttpHandler
{
    Proxy = new WebProxy("http://proxy.example.com:8080"),
    PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    SslOptions = new SslClientAuthenticationOptions
    {
        // Trusts only the enterprise root CA, which signs every certificate the inspecting proxy presents.
        CertificateChainPolicy = new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            CustomTrustStore = { enterpriseRootCa }
        }
    }
};

var provider = new OctopusFeatureProvider(new OctopusFeatureConfiguration(clientIdentifier, new ProductMetadata("MyProductName"))
{
    HttpMessageHandler = handler
});
```

On .NET Framework, use an `HttpClientHandler`. This needs .NET Framework 4.7.1 or later, which added `ServerCertificateCustomValidationCallback`:

```c#
var enterpriseRootCa = new X509Certificate2("enterprise-root-ca.cer");

var handler = new HttpClientHandler
{
    Proxy = new WebProxy("http://proxy.example.com:8080"),
    ServerCertificateCustomValidationCallback = (request, certificate, chain, errors) =>
    {
        if (errors == SslPolicyErrors.None)
        {
            return true;
        }

        if (errors != SslPolicyErrors.RemoteCertificateChainErrors)
        {
            return false;
        }

        // Accepts the chain only if it ends at the enterprise root CA.
        chain.ChainPolicy.ExtraStore.Add(enterpriseRootCa);
        chain.ChainPolicy.VerificationFlags = X509VerificationFlags.AllowUnknownCertificateAuthority;
        return chain.Build(certificate)
            && chain.ChainElements[chain.ChainElements.Count - 1].Certificate.RawData.SequenceEqual(enterpriseRootCa.RawData);
    }
};

// HttpClientHandler has no connection lifetime setting. On .NET Framework, set one on the service point for the server instead.
ServicePointManager.FindServicePoint(new Uri("https://features.octopus.com")).ConnectionLeaseTimeout = (int)TimeSpan.FromMinutes(5).TotalMilliseconds;

var provider = new OctopusFeatureProvider(new OctopusFeatureConfiguration(clientIdentifier, new ProductMetadata("MyProductName"))
{
    HttpMessageHandler = handler
});
```

Things to know:

- The provider never disposes the handler. You own it, and can share it with the rest of your application or with other providers.
- Set a connection lifetime so a long-running process picks up DNS changes for the Feature Flags service: `PooledConnectionLifetime` on a `SocketsHttpHandler`, or `ServicePoint.ConnectionLeaseTimeout` on .NET Framework, as shown above.
- The handler, and any proxy it routes through, can see the client identifier the provider sends as a Bearer token. The provider adds it only to its own requests, not to other requests made through the same handler.
- Trust a specific root CA as shown. Don't turn certificate validation off.
- The provider reads the handler once, when it's constructed.
