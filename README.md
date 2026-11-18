KerFix Manager

**Sistema de gestión para servicios técnicos de computadores.**

KerFix Manager es una aplicación de escritorio desarrollada para administrar clientes, equipos, servicios técnicos, repuestos y despachos desde una interfaz sencilla y organizada.

Tecnologías utilizadas

- **C# / .NET:** Desarrollo del sistema.
- **WPF / XAML:** Interfaz gráfica de escritorio.
- **ASP.NET Core Web API:** Comunicación entre la aplicación y la base de datos.
- **PostgreSQL:** Almacenamiento de información.
- **Entity Framework Core:** Acceso y gestión de datos.

Funcionalidades

- **Clientes:** Registro, consulta y administración de clientes y equipos.
- **Inventario:** Gestión de repuestos, cantidades y características.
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
