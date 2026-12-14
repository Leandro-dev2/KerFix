KerFix Manager

**Sistema de gestión para servicios técnicos de computadores.**

### Versión 1.1.0 para Windows x64

El inicio muestra las recepciones de los últimos 7 o 14 días y su estado actual. En ventanas estrechas, Servicios y Venta separan la lista y el formulario en pestañas.

El inventario busca imágenes de referencia en Wikimedia Commons cuando reconoce una marca y un modelo en el nombre del producto o en el tipo y la especificación del repuesto. Solo envía la marca y el modelo detectados. Las miniaturas y los créditos se guardan durante 30 días en `%LOCALAPPDATA%\KerFix\Referencias`. Pasa el puntero sobre una foto para consultar su procedencia y licencia. Si no hay coincidencia o conexión, se muestra el icono de categoría.

KerFix Manager es una aplicación de escritorio desarrollada para administrar clientes, equipos, servicios técnicos, repuestos y despachos desde una interfaz sencilla y organizada.

Tecnologías utilizadas

- **C# / .NET:** Desarrollo del sistema.
- **WPF / XAML:** Interfaz gráfica de escritorio.
- **ASP.NET Core Web API:** Comunicación entre la aplicación y la base de datos.
- **PostgreSQL:** Almacenamiento de información.
- **Entity Framework Core:** Acceso y gestión de datos.

Funcionalidades

- **Clientes:** Registro, consulta y administración de clientes y equipos.
- **Inventario:** Gestión de repuestos y productos para venta, con precios y existencias.
- **Venta:** Registro de ventas de productos y repuestos por cantidad, con descuento de existencias e historial.
- **Ingresos:** Totales de despachos y ventas con filtros por día, semana y mes.
- **Servicios:** Administración de los servicios técnicos disponibles.
- **Registros:** Ingreso de equipos, diagnósticos y seguimiento de estados.
- **Despachos:** Registro de trabajos realizados, repuestos utilizados y costos.
- **Documentación:** Generación de comprobantes de despacho en PDF.

Flujo de trabajo

1. Registrar al cliente y su equipo.
2. Crear un registro de ingreso con el problema reportado.
3. Revisar el equipo y actualizar el estado del servicio.
4. Registrar el trabajo realizado y los repuestos utilizados.
5. Generar el despacho y su comprobante PDF.

Estados de los registros

- **En revisión:** Equipo ingresado para evaluación.
- **Pendiente:** Equipo en espera o proceso de atención.
- **Completado:** Trabajo finalizado y despacho generado.

Arquitectura

El sistema utiliza una arquitectura cliente-servidor:

**WPF → ASP.NET Core Web API → PostgreSQL**

La aplicación de escritorio consume los servicios de la API, que se encarga de gestionar la información almacenada en PostgreSQL.

Desarrollo

Proyecto desarrollado como herramienta de gestión para **KerFix**, un servicio técnico de computadores.

Actualmente orientado a la administración interna del negocio.

La solución `KerFix.slnx` reúne las fuentes de la API en `KerFix/` y de la aplicación WPF en `KerfixDesktop/`. La publicación local actual se encuentra en `Publicacion-actualizada/`.

Para compilar y actualizar esa publicación desde la carpeta del repositorio, cierra la aplicación y ejecuta lo siguiente.

```powershell
dotnet build KerFix.slnx -c Release
dotnet publish KerFix/KerFix.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o Publicacion-actualizada/API
dotnet publish KerfixDesktop/KerfixDesktop.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o Publicacion-actualizada
```

La configuración local de PostgreSQL se realiza mediante la conexión `ConnectionStrings:KerFixConnection`. Conserva una copia de la configuración local antes de publicar. Al iniciar, la API aplica los ajustes de esquema para productos, ventas, devoluciones y despachos. Haz una copia de seguridad de la base antes del primer inicio de una versión nueva.
