using System.Net;
using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;

namespace LexBill.Api.Common.Storage;

public sealed class S3FileStorage : IFileStorage, IDisposable
{
    private readonly AmazonS3Client _client;
    private readonly string _bucket;

    public S3FileStorage(IOptions<StorageOptions> options)
    {
        var opts = options.Value;
        if (string.IsNullOrWhiteSpace(opts.S3Bucket))
        {
            throw new InvalidOperationException("Storage:S3Bucket must be configured when Storage:Provider is S3.");
        }

        if (string.IsNullOrWhiteSpace(opts.S3AccessKeyId) || string.IsNullOrWhiteSpace(opts.S3SecretAccessKey))
        {
            throw new InvalidOperationException("Storage:S3AccessKeyId and Storage:S3SecretAccessKey must be configured when Storage:Provider is S3.");
        }

        _bucket = opts.S3Bucket;

        var config = new AmazonS3Config
        {
            ForcePathStyle = opts.S3ForcePathStyle,
        };

        if (!string.IsNullOrWhiteSpace(opts.S3Endpoint))
        {
            config.ServiceURL = opts.S3Endpoint;
            config.AuthenticationRegion = string.IsNullOrWhiteSpace(opts.S3Region) ? "auto" : opts.S3Region;
        }
        else
        {
            config.RegionEndpoint = RegionEndpoint.GetBySystemName(
                string.IsNullOrWhiteSpace(opts.S3Region) ? "us-east-1" : opts.S3Region);
        }

        var credentials = new BasicAWSCredentials(opts.S3AccessKeyId, opts.S3SecretAccessKey);
        _client = new AmazonS3Client(credentials, config);
    }

    public async Task SaveAsync(string storageKey, Stream content, string contentType, CancellationToken ct = default)
    {
        if (content.CanSeek)
        {
            content.Position = 0;
        }

        var request = new PutObjectRequest
        {
            BucketName = _bucket,
            Key = storageKey,
            InputStream = content,
            ContentType = contentType,
            // Required for Cloudflare R2 and some S3-compatible endpoints.
            DisablePayloadSigning = true,
            DisableDefaultChecksumValidation = true,
        };

        await _client.PutObjectAsync(request, ct);
    }

    public async Task<Stream?> OpenReadAsync(string storageKey, CancellationToken ct = default)
    {
        try
        {
            var response = await _client.GetObjectAsync(new GetObjectRequest
            {
                BucketName = _bucket,
                Key = storageKey,
            }, ct);

            var memory = new MemoryStream();
            using (response)
            await using (var responseStream = response.ResponseStream)
            {
                await responseStream.CopyToAsync(memory, ct);
            }

            memory.Position = 0;
            return memory;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound || ex.ErrorCode == "NoSuchKey")
        {
            return null;
        }
    }

    public async Task DeleteAsync(string storageKey, CancellationToken ct = default)
    {
        await _client.DeleteObjectAsync(new DeleteObjectRequest
        {
            BucketName = _bucket,
            Key = storageKey,
        }, ct);
    }

    public void Dispose() => _client.Dispose();
}
