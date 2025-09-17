# Test script for Category Image Upload functionality
# This script tests the category image upload endpoints

$baseUrl = "https://localhost:7001"
$apiUrl = "$baseUrl/api/Category"

Write-Host "=== Testing Category Image Functionality ===" -ForegroundColor Green
Write-Host ""

# Test 1: Get all categories (should now include image fields)
Write-Host "Test 1: Get All Categories (with image fields)" -ForegroundColor Yellow
try {
    $response = Invoke-RestMethod -Uri "$apiUrl" -Method GET -ErrorAction Stop
    
    Write-Host "Success! Retrieved $($response.Count) categories" -ForegroundColor Green
    
    foreach ($category in $response) {
        Write-Host "  Category: $($category.name)" -ForegroundColor Cyan
        Write-Host "    ID: $($category.id)" -ForegroundColor Gray
        Write-Host "    Description: $($category.description)" -ForegroundColor Gray
        Write-Host "    Question Count: $($category.questionCount)" -ForegroundColor Gray
        Write-Host "    Image File: $($category.imageFileName)" -ForegroundColor Gray
        Write-Host "    Image URL: $($category.imageUrl)" -ForegroundColor Gray
        Write-Host ""
    }
}
catch {
    Write-Host "Error: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host ""

# Test 2: Get specific category (should include image fields)
Write-Host "Test 2: Get Category by ID (with image fields)" -ForegroundColor Yellow
$testCategoryId = 1
try {
    $response = Invoke-RestMethod -Uri "$apiUrl/$testCategoryId" -Method GET -ErrorAction Stop
    
    Write-Host "Success! Retrieved category details:" -ForegroundColor Green
    Write-Host "  Name: $($response.name)" -ForegroundColor Cyan
    Write-Host "  Description: $($response.description)" -ForegroundColor Gray
    Write-Host "  Question Count: $($response.questionCount)" -ForegroundColor Gray
    Write-Host "  Image File: $($response.imageFileName)" -ForegroundColor Gray
    Write-Host "  Image URL: $($response.imageUrl)" -ForegroundColor Gray
}
catch {
    Write-Host "Error: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host ""

# Test 3: Test image upload endpoint (without actual file)
Write-Host "Test 3: Test Image Upload Endpoint (No File)" -ForegroundColor Yellow
try {
    $response = Invoke-WebRequest -Uri "$apiUrl/$testCategoryId/upload-image" -Method POST -ErrorAction Stop
    Write-Host "Unexpected success: $($response.StatusCode)" -ForegroundColor Red
}
catch {
    $statusCode = $_.Exception.Response.StatusCode
    Write-Host "Expected error occurred - Status: $statusCode (Bad Request)" -ForegroundColor Green
    Write-Host "This is correct - no file was provided" -ForegroundColor Green
}

Write-Host ""

# Test 4: Test image delete endpoint
Write-Host "Test 4: Test Image Delete Endpoint" -ForegroundColor Yellow
try {
    $response = Invoke-WebRequest -Uri "$apiUrl/$testCategoryId/image" -Method DELETE -ErrorAction Stop
    $content = $response.Content | ConvertFrom-Json
    Write-Host "Response: $($content.message)" -ForegroundColor Green
}
catch {
    $statusCode = $_.Exception.Response.StatusCode
    Write-Host "Error occurred - Status: $statusCode" -ForegroundColor Yellow
    Write-Host "This is expected if category has no image" -ForegroundColor Gray
}

Write-Host ""

# Test 5: Check static file serving
Write-Host "Test 5: Test Static File Serving" -ForegroundColor Yellow
$testImageUrl = "$baseUrl/images/categories/sample-category.txt"
try {
    $response = Invoke-WebRequest -Uri $testImageUrl -Method GET -ErrorAction Stop
    Write-Host "Success! Static files are being served correctly" -ForegroundColor Green
    Write-Host "Status: $($response.StatusCode)" -ForegroundColor Gray
}
catch {
    Write-Host "Error: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host "Note: This might be expected if the file doesn't exist" -ForegroundColor Gray
}

Write-Host ""
Write-Host "=== Category Image Tests Complete ===" -ForegroundColor Green
Write-Host ""
Write-Host "To fully test image upload:" -ForegroundColor Cyan
Write-Host "1. Use Postman or similar tool to upload actual image files" -ForegroundColor Cyan
Write-Host "2. POST to: $apiUrl/{categoryId}/upload-image" -ForegroundColor Cyan
Write-Host "3. Include image file in form-data with key 'imageFile'" -ForegroundColor Cyan
Write-Host ""
Write-Host "Database Schema Update Required:" -ForegroundColor Yellow
Write-Host "Run: sqlcmd -S your_server -d your_database -i add_category_image_field.sql" -ForegroundColor Yellow
