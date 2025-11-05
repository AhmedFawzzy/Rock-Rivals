# Google Authentication 500 Error - Production Troubleshooting Guide

## 🚨 Issue Description
The Google token login API (`/api/v2/login/google-token-login`) works locally but returns a 500 Internal Server Error in production.

## 🔍 Common Causes & Solutions

### 1. **Missing NuGet Package**
**Cause:** `Google.Apis.Auth` package not installed or not deployed to production.

**Solution:**
```bash
# Check if package is installed
dotnet list package | grep Google.Apis.Auth

# Install if missing
dotnet add package Google.Apis.Auth
```

### 2. **Database Connection Issues**
**Cause:** Production database connection string is incorrect or database is not accessible.

**Check:**
- Verify connection string in production `appsettings.json`
- Test database connectivity from production server
- Ensure Identity tables exist in production database

**Solution:**
```sql
-- Run this query to check if Identity tables exist
SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES 
WHERE TABLE_NAME LIKE 'AspNet%'
```

### 3. **Google Client Configuration**
**Cause:** Google Client ID/Secret not configured for production domain.

**Check:**
- Verify `GoogleClientId` in production appsettings
- Ensure Google OAuth app is configured for production domain
- Check if production domain is in Google Console authorized origins

### 4. **Network Connectivity**
**Cause:** Production server cannot reach Google's authentication servers.

**Test:**
```bash
# Test connectivity to Google from production server
curl -I https://www.googleapis.com/oauth2/v3/certs
```

### 5. **SSL/TLS Certificate Issues**
**Cause:** Production server has SSL certificate problems when calling Google APIs.

**Solution:**
- Update certificates on production server
- Check if `TrustServerCertificate=true` is needed in connection string

### 6. **Environment Variables**
**Cause:** Environment-specific configuration not set in production.

**Check:**
- Verify all required environment variables are set
- Compare local vs production configuration

## 🛠️ Debugging Steps

### Step 1: Check Server Logs
Look for detailed error messages in production logs:
```bash
# Check application logs
tail -f /var/log/your-app/app.log

# Or check Windows Event Logs if on Windows Server
```

### Step 2: Use Enhanced Error Logging
The updated `TokenAuthController.cs` now provides more detailed error information:
- Exception type
- Specific error messages
- Stack traces (in development)

### Step 3: Test with Diagnostic Script
Use the provided `diagnose_google_auth_issue.ps1` script:
```powershell
.\diagnose_google_auth_issue.ps1 -BaseUrl "https://your-production-url" -GoogleIdToken "your-test-token" -Verbose
```

### Step 4: Verify Dependencies
Check if all required packages are deployed:
```bash
# List all packages in production
dotnet list package --include-transitive | grep -E "(Google|Auth|Identity)"
```

## 🔧 Quick Fixes

### Fix 1: Add Missing Using Statements
Ensure these are in your `AuthService.cs`:
```csharp
using Google.Apis.Auth;
using Google.Apis.Auth.OAuth2;
using System.Net.Http;
```

### Fix 2: Update Connection String
Ensure production connection string includes necessary parameters:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=your-server;Database=your-db;User Id=user;Password=pass;TrustServerCertificate=true;MultipleActiveResultSets=true"
  }
}
```

### Fix 3: Configure Google Client for Production
In Google Cloud Console:
1. Go to APIs & Services > Credentials
2. Edit your OAuth 2.0 client
3. Add production domain to "Authorized JavaScript origins"
4. Add production callback URL to "Authorized redirect URIs"

## 📋 Checklist for Production Deployment

- [ ] `Google.Apis.Auth` NuGet package installed
- [ ] Database connection string correct
- [ ] Identity tables exist in production database
- [ ] Google Client ID configured for production domain
- [ ] Production server can reach Google APIs
- [ ] SSL certificates are valid
- [ ] All environment variables set
- [ ] Application logs accessible for debugging

## 🚀 Testing After Fixes

1. Deploy the updated `TokenAuthController.cs` with enhanced logging
2. Test with the diagnostic script
3. Check logs for specific error details
4. Verify Google token validation works
5. Test end-to-end authentication flow

## 📞 If Issue Persists

If the issue continues after trying these solutions:

1. **Capture Full Error Details:**
   - Check application logs for complete stack trace
   - Note the exact error message and type
   - Document the steps that lead to the error

2. **Compare Environments:**
   - Export local configuration
   - Compare with production configuration
   - Check for any missing environment-specific settings

3. **Test Components Individually:**
   - Test database connectivity separately
   - Test Google token validation in isolation
   - Verify JWT generation works

The enhanced error logging in the updated controller should provide much more specific information about what's failing in production.
