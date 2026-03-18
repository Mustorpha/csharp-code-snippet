using IdentityServer4.Configuration;
using IdentityServer4.Extensions;
using IdentityServer4.Models;
using IdentityServer4.Services;
using IdentityServer4.Stores;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System.Security.Claims;

namespace Innovastra.SIGMA.IdentityServer.Services
{
    public class CustomTokenService : DefaultTokenService
    {
        private readonly ITenantResolver _tenantResolver;
        private readonly ILogger<CustomTokenService> _logger;

        public CustomTokenService(
            IClaimsService claimsProvider,
            IReferenceTokenStore referenceTokenStore,
            ITokenCreationService creationService,
            IHttpContextAccessor httpContextAccessor,
            ISystemClock clock,
            IKeyMaterialService keyMaterialService,
            IdentityServerOptions options,
            ILogger<DefaultTokenService> logger,
            ITenantResolver tenantResolver,
            ILogger<CustomTokenService> customLogger) 
            : base(claimsProvider, referenceTokenStore, creationService, httpContextAccessor, clock, keyMaterialService, options, logger)
        {
            _tenantResolver = tenantResolver;
            _logger = customLogger;
        }

        public override async Task<Token> CreateAccessTokenAsync(TokenCreationRequest request)
        {
            var token = await base.CreateAccessTokenAsync(request);
            
            try
            {
                // Get tenant information from client
                var clientId = request.ValidatedRequest?.Client?.ClientId;
                if (!string.IsNullOrEmpty(clientId))
                {
                    var (tenantId, tenantName) = await _tenantResolver.ResolveTenantAsync(clientId);
                    
                    if (!string.IsNullOrEmpty(tenantId))
                    {
                        // Get tenant-specific audience
                        var customAudience = GetTenantAudience(clientId, tenantId, tenantName);
                        
                        if (!string.IsNullOrEmpty(customAudience))
                        {
                            // Replace or add the custom audience
                            var audiences = token.Audiences?.ToList() ?? new List<string>();
                            
                            // Remove default audiences and add our custom one
                            audiences.Clear();
                            audiences.Add(customAudience);
                            
                            token.Audiences = audiences;
                            
                            _logger.LogDebug("Set custom audience {Audience} for client {ClientId} tenant {TenantId}", 
                                customAudience, clientId, tenantId);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error setting custom audience for token");
                // Don't fail token creation, just log the error
            }
            
            return token;
        }

        private string GetTenantAudience(string clientId, string tenantId, string? tenantName)
        {
            // Map client-tenant combinations to appropriate API audiences
            return clientId.ToLower() switch
            {
                "onecare.web" or "onecare.spa" or "onecare.mobile" => "api.onecare.innovastra.com",
                "tamiin.web" or "tamiin.spa" or "tamiin.mobile" => "api.tamiin.innovastra.com",
                "sigma.web" or "sigma.admin" => "api.sigma.innovastra.com",
                _ => tenantName?.ToLower() switch
                {
                    "onecare" => "api.onecare.innovastra.com",
                    "tamiin" => "api.tamiin.innovastra.com",
                    _ => "api.sigma.innovastra.com" // Default fallback
                }
            };
        }
    }
}
