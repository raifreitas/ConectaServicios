# Run within Probar-CicloCompleto.ps1 against its disposable database.
$anonymous = [Net.Http.HttpClient]::new()
$anonymous.BaseAddress = [Uri]$url
try {
    $null = Read (Send $anonymous GET '/api/catalogo/mapa?tipo=incorrecto') 400
    $null = Read (Send $anonymous GET '/api/catalogo/mapa?pagina=0') 400
    $null = Read (Send $anonymous GET ('/api/catalogo/mapa?buscar=' + ('a' * 151))) 400
    Check $true 'Mapa: validación de tipo, página y longitud de búsqueda.'

    $serviceRoute = '/api/catalogo/mapa?tipo=servicios&buscar=Servicio%20integral'
    $productRoute = '/api/catalogo/mapa?tipo=productos'
    $nearby = '&latitud=-3.749120&longitud=-73.253830&radioMetros=30'
    $siteId = $sedes[0].sedeId
    $null = Sql "UPDATE d SET Latitud=-3.749120,Longitud=-73.253830 FROM dbo.Direccion d JOIN dbo.Sede s ON s.DireccionId=d.DireccionId WHERE s.SedeId=$siteId;"
    # Employee tests may have changed state or assignment. Restore only the test fixture.
    $null = Sql "UPDATE dbo.Negocio SET Estado='ACTIVO' WHERE NegocioId=$bid; UPDATE dbo.Sede SET Activa=1 WHERE SedeId=$siteId; UPDATE dbo.Servicio SET Activo=1 WHERE ServicioId=$sid; UPDATE dbo.Profesional SET Activo=1 WHERE ProfesionalId=$professionalId; IF NOT EXISTS(SELECT 1 FROM dbo.ProfesionalServicio WHERE ProfesionalId=$professionalId AND ServicioId=$sid) INSERT dbo.ProfesionalServicio VALUES($professionalId,$sid);"
    $withoutLocation = Read (Send $anonymous GET $serviceRoute) 200
    $productWithoutLocation = Read (Send $anonymous GET $productRoute) 200
    Check ($withoutLocation.total -eq 0 -and $withoutLocation.items.Count -eq 0 -and $withoutLocation.pagina -eq 1 -and
        $withoutLocation.tamanoPagina -eq 50 -and $productWithoutLocation.total -eq 0 -and $productWithoutLocation.items.Count -eq 0) 'Mapa sin ubicación: HTTP 200 y página vacía para servicios y productos.'
    $partial = Read (Send $anonymous GET "$serviceRoute&radioMetros=30") 400
    $invalid = Read (Send $anonymous GET "$serviceRoute&latitud=91&longitud=-73.253830&radioMetros=30") 400
    Check ($partial.detail -match 'latitud y longitud válidas' -and $invalid.detail -eq $partial.detail) 'Mapa con ubicación incompleta o inválida: HTTP 400 con detalle.'

    $map = Read (Send $anonymous GET "$serviceRoute$nearby") 200
    $match = @($map.items | Where-Object { $_.itemId -eq $sid -and $_.sedeId -eq $siteId })
    Check ($match.Count -eq 1 -and $match[0].latitud -eq -3.749120 -and $match[0].longitud -eq -73.253830) 'Mapa público: servicio en su sede con coordenadas, sin duplicación por horarios.'
    $fields = @($match[0].PSObject.Properties.Name)
    Check ('cuentaId' -notin $fields -and 'clienteId' -notin $fields -and 'correo' -notin $fields -and $match[0].direccion -eq 'Calle Prueba 100') 'Mapa: proyección comercial sin identidad ni dirección privada de clientes.'
    $outside = Read (Send $anonymous GET "$serviceRoute&latitud=-3.750120&longitud=-73.253830&radioMetros=30") 200
    Check (@($outside.items | Where-Object sedeId -eq $siteId).Count -eq 0) 'Mapa con coordenadas válidas: la sede fuera del radio de 30 m queda excluida.'

    $null = Sql "UPDATE d SET Latitud=NULL,Longitud=NULL FROM dbo.Direccion d JOIN dbo.Sede s ON s.DireccionId=d.DireccionId WHERE s.SedeId=$siteId;"
    $missing = Read (Send $anonymous GET "$serviceRoute$nearby") 200
    $missingRow = @($missing.items | Where-Object { $_.itemId -eq $sid -and $_.sedeId -eq $siteId })
    Check ($missingRow.Count -eq 0) 'Mapa con ubicación válida: una sede sin coordenadas queda excluida sin error.'
    $null = Sql "UPDATE d SET Latitud=-3.749120,Longitud=-73.253830 FROM dbo.Direccion d JOIN dbo.Sede s ON s.DireccionId=d.DireccionId WHERE s.SedeId=$siteId;"

    $secondary = Read (Send $owner POST "/api/negocios/$bid/sedes" @{
        nombre='Secundaria de mapa';distritoId='160101';linea='Calle Prueba 200';latitud=-3.749120;longitud=-73.253830
    }) 201
    $secondaryId = $secondary.sedeId
    $active = Read (Send $anonymous GET "$productRoute$nearby") 200
    $null = Sql "UPDATE dbo.Sede SET Activa=0 WHERE SedeId=$secondaryId AND EsPrincipal=0;"
    $inactive = Read (Send $anonymous GET "$productRoute$nearby") 200
    Check (@($active.items | Where-Object sedeId -eq $secondaryId).Count -gt 0 -and
        @($inactive.items | Where-Object sedeId -eq $secondaryId).Count -eq 0) 'Mapa: excluye la sede secundaria al inactivarla.'
    $null = Sql "UPDATE dbo.Negocio SET Estado='SUSPENDIDO' WHERE NegocioId=$bid;"
    $suspended = Read (Send $anonymous GET "$productRoute$nearby") 200
    Check (@($suspended.items | Where-Object negocioId -eq $bid).Count -eq 0) 'Mapa: excluye productos de negocios suspendidos.'
    $null = Sql "UPDATE dbo.Negocio SET Estado='ACTIVO' WHERE NegocioId=$bid;"
    $productMap = Read (Send $anonymous GET "$productRoute$nearby") 200
    Check (@($productMap.items | Where-Object negocioId -eq $bid).Count -gt 0) 'Mapa: publica ubicaciones de negocios con productos activos.'
    $injection = Read (Send $anonymous GET ('/api/catalogo/mapa?buscar=' + [Uri]::EscapeDataString("' OR 1=1--") + $nearby)) 200
    Check ($injection.total -eq 0) 'Mapa: el texto de búsqueda se trata como dato, no como SQL.'
    $farPage = Read (Send $anonymous GET "/api/catalogo/mapa?pagina=100000$nearby") 200
    Check ($farPage.items.Count -eq 0 -and $farPage.tamanoPagina -eq 50) 'Mapa: paginación acotada y página vacía.'
} finally { $anonymous.Dispose() }
