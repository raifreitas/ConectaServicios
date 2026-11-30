# Run within Probar-CicloCompleto.ps1 against its disposable database.
$anonymous = [Net.Http.HttpClient]::new()
$anonymous.BaseAddress = [Uri]$url
try {
    $null = Read (Send $anonymous GET '/api/catalogo/mapa?tipo=incorrecto') 400
    $null = Read (Send $anonymous GET '/api/catalogo/mapa?pagina=0') 400
    $null = Read (Send $anonymous GET ('/api/catalogo/mapa?buscar=' + ('a' * 151))) 400
    Check $true 'Mapa: validación de tipo, página y longitud de búsqueda.'

    $siteId = $sedes[0].sedeId
    $null = Sql "UPDATE d SET Latitud=-3.749120,Longitud=-73.253830 FROM dbo.Direccion d JOIN dbo.Sede s ON s.DireccionId=d.DireccionId WHERE s.SedeId=$siteId;"
    # Employee tests may have changed state or assignment. Restore only the test fixture.
    $null = Sql "UPDATE dbo.Negocio SET Estado='ACTIVO' WHERE NegocioId=$bid; UPDATE dbo.Sede SET Activa=1 WHERE SedeId=$siteId; UPDATE dbo.Servicio SET Activo=1 WHERE ServicioId=$sid; UPDATE dbo.Profesional SET Activo=1 WHERE ProfesionalId=$professionalId; IF NOT EXISTS(SELECT 1 FROM dbo.ProfesionalServicio WHERE ProfesionalId=$professionalId AND ServicioId=$sid) INSERT dbo.ProfesionalServicio VALUES($professionalId,$sid);"
    $map = Read (Send $anonymous GET '/api/catalogo/mapa?tipo=servicios&buscar=Servicio%20integral') 200
    $match = @($map.items | Where-Object { $_.itemId -eq $sid -and $_.sedeId -eq $siteId })
    Check ($match.Count -eq 1 -and $match[0].latitud -eq -3.749120 -and $match[0].longitud -eq -73.253830) 'Mapa público: servicio en su sede con coordenadas, sin duplicación por horarios.'
    $fields = @($match[0].PSObject.Properties.Name)
    Check ('cuentaId' -notin $fields -and 'clienteId' -notin $fields -and 'correo' -notin $fields -and $match[0].direccion -eq 'Calle Prueba 100') 'Mapa: proyección comercial sin identidad ni dirección privada de clientes.'

    $null = Sql "UPDATE d SET Latitud=NULL,Longitud=NULL FROM dbo.Direccion d JOIN dbo.Sede s ON s.DireccionId=d.DireccionId WHERE s.SedeId=$siteId;"
    $missing = Read (Send $anonymous GET '/api/catalogo/mapa?tipo=servicios&buscar=Servicio%20integral') 200
    $missingRow = @($missing.items | Where-Object { $_.itemId -eq $sid -and $_.sedeId -eq $siteId })
    Check ($missingRow.Count -eq 1 -and $null -eq $missingRow[0].latitud -and $null -eq $missingRow[0].longitud) 'Mapa: sede sin coordenadas conserva dirección sin inventar un marcador.'

    $null = Sql "UPDATE dbo.Sede SET Activa=0 WHERE SedeId=$siteId;"
    $inactive = Read (Send $anonymous GET '/api/catalogo/mapa?tipo=servicios&buscar=Servicio%20integral') 200
    Check (@($inactive.items | Where-Object sedeId -eq $siteId).Count -eq 0) 'Mapa: excluye sedes inactivas.'
    $null = Sql "UPDATE dbo.Sede SET Activa=1 WHERE SedeId=$siteId; UPDATE dbo.Negocio SET Estado='SUSPENDIDO' WHERE NegocioId=$bid;"
    $suspended = Read (Send $anonymous GET '/api/catalogo/mapa?tipo=productos') 200
    Check (@($suspended.items | Where-Object negocioId -eq $bid).Count -eq 0) 'Mapa: excluye productos de negocios suspendidos.'
    $null = Sql "UPDATE dbo.Negocio SET Estado='ACTIVO' WHERE NegocioId=$bid;"
    $productMap = Read (Send $anonymous GET '/api/catalogo/mapa?tipo=productos') 200
    Check (@($productMap.items | Where-Object negocioId -eq $bid).Count -gt 0) 'Mapa: publica ubicaciones de negocios con productos activos.'
    $injection = Read (Send $anonymous GET ('/api/catalogo/mapa?buscar=' + [Uri]::EscapeDataString("' OR 1=1--"))) 200
    Check ($injection.total -eq 0) 'Mapa: el texto de búsqueda se trata como dato, no como SQL.'
    $farPage = Read (Send $anonymous GET '/api/catalogo/mapa?pagina=100000') 200
    Check ($farPage.items.Count -eq 0 -and $farPage.tamanoPagina -eq 50) 'Mapa: paginación acotada y página vacía.'
} finally { $anonymous.Dispose() }
