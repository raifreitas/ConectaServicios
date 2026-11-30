# Editar la interfaz en Visual Studio

En el Explorador de soluciones despliega **src → ConectaServicios.App**. Las pantallas de este proyecto se dibujan con controles MAUI escritos en C#. Para localizar un botón por su texto visible, pulsa **Ctrl+Mayús+F**, escribe por ejemplo **Ver horarios** y busca en la solución. Haz doble clic en el resultado de HomePage.cs.

| Quiero cambiar | Archivo y punto de entrada |
| --- | --- |
| El color principal, el fondo o el texto | **Interfaz/Ui.cs**. La paleta comienza con Ink (texto), Teal (acento) y Paper (fondo). En los botones secundarios Teal se usa para el texto. |
| Todos los botones, tarjetas o campos que comparten estilo | **Interfaz/Ui.cs**. Action crea botones, Card envuelve el contenido con un borde, Field crea un campo y Text crea una etiqueta. |
| El catálogo, el buscador o Mis reservas | **Pantallas/HomePage.cs**. ServiceView dibuja cada servicio. BookingView dibuja cada reserva. |
| Los turnos disponibles o el botón Reservar | **Pantallas/ServicePage.cs**, método SlotView. |
| Ingresar o Crear una cuenta | **Pantallas/AccountPage.cs**. |
| La barra de navegación, el tamaño inicial o la primera pantalla | **MauiProgram.cs**, método CreateWindow. |

## Prueba con un solo botón

Abre **Pantallas/ServicePage.cs**, pulsa **Ctrl+F** y busca `Ui.Action(libre ? "Solicitar" : slot.Estado)`. La primera línea del ejemplo ya existe. Añade las dos siguientes debajo de ella.

```csharp
var button = Ui.Action(libre ? "Solicitar" : slot.Estado);
button.BackgroundColor = Color.FromArgb("#56399B");
button.CornerRadius = 20;
```

Guarda con **Ctrl+S**, detén la ejecución si estaba abierta e inicia el perfil de API y app con **F5**. En el catálogo, pulsa **Ver horarios** en un servicio con turnos disponibles. Cada botón **Solicitar** de esa lista se verá morado y más redondeado. La línea `button.Clicked += ...` sigue definiendo la acción al pulsarlo.

## Aplica un cambio a toda la aplicación

Para cambiar el verde compartido, abre **Interfaz/Ui.cs** y sustituye `#09645E` en Teal por el color que prefieras. Para redondear todos los botones creados por Action, cambia allí `CornerRadius = 9`. Para las tarjetas, busca `new RoundRectangle { CornerRadius = 12 }` dentro de Card. Un radio de cero da esquinas rectas. Un valor mayor aumenta la curva. Las propiedades asignadas por una pantalla después de llamar a Action prevalecen para ese control.

## Cómo leer una pantalla

En **Pantallas/ServicePage.cs**, SlotView recibe los datos de un turno y devuelve lo que ves. `Ui.Text(...)` crea las etiquetas, `VerticalStackLayout` las apila, `Grid` coloca el texto y el botón en columnas, y `Ui.Card(card)` añade el borde exterior. Cambia **Spacing** para separar controles y **Padding** para dejar espacio dentro del borde. Desde una llamada como `Ui.Card`, haz clic en el nombre y pulsa **F12** para abrir su definición. El archivo **Platforms/Windows/App.xaml** corresponde al arranque de Windows. Las pantallas del catálogo, la agenda y el acceso están en los tres archivos C# de la tabla.


