using System;
using System.Collections.Generic;
using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace SistemaTienda
{
    public partial class TicketWindow : Window
    {
        public class ProductoTicket
        {
            public int Cantidad { get; set; }
            public string Nombre { get; set; }
            public decimal Precio { get; set; }
            public decimal Subtotal { get; set; }
        }

        public TicketWindow(
            long folio,
            DateTime fecha,
            string cajero,
            string turno,
            List<ProductoTicket> productos,
            decimal subtotal,
            decimal iva,
            decimal total,
            string metodoPago,
            decimal pagoCon,
            decimal cambio,
            string tipoID)
        {
            InitializeComponent();

            // Cargar datos en los controles
            txtFolio.Text = folio.ToString("D6");  // Formato: 000001
            txtFecha.Text = fecha.ToString("dd/MM/yyyy HH:mm:ss");
            txtCajero.Text = cajero;
            txtTurno.Text = turno;

            lstProductos.ItemsSource = productos;

            txtSubtotal.Text = subtotal.ToString("C2");
            txtIVA.Text = iva.ToString("C2");
            txtTotal.Text = total.ToString("C2");

            txtMetodoPago.Text = metodoPago;
            txtTipoID.Text = tipoID;

            // Mostrar/ocultar panel de efectivo
            if (metodoPago == "Efectivo")
            {
                pnlPagoEfectivo.Visibility = Visibility.Visible;
                txtPagoCon.Text = pagoCon.ToString("C2");
                txtCambio.Text = cambio.ToString("C2");
            }
            else
            {
                pnlPagoEfectivo.Visibility = Visibility.Collapsed;
            }
        }

        private void Header_MouseLeftButtonDown(object sender,
    System.Windows.Input.MouseButtonEventArgs e)
        {
            if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
                this.DragMove();
        }
        private void BtnImprimir_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                PrintDialog printDialog = new PrintDialog();

                if (printDialog.ShowDialog() == true)
                {
                    // Crear documento para imprimir
                    FlowDocument flowDocument = new FlowDocument();
                    flowDocument.PagePadding = new Thickness(20);
                    flowDocument.ColumnWidth = double.PositiveInfinity;

                    // Clonar el contenido del ticket
                    var ticketCopy = CloneTicketContent();

                    // Agregar al documento
                    BlockUIContainer container = new BlockUIContainer(ticketCopy);
                    flowDocument.Blocks.Add(container);

                    // Crear IDocumentPaginatorSource
                    IDocumentPaginatorSource idpSource = flowDocument;

                    // Imprimir
                    printDialog.PrintDocument(idpSource.DocumentPaginator, $"Ticket-{txtFolio.Text}");

                    MessageBox.Show("✅ Ticket enviado a impresión", "Impresión",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"❌ Error al imprimir:\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private StackPanel CloneTicketContent()
        {
            var panel = new StackPanel
            {
                Background = Brushes.White,
                Width = 350
            };

            // Encabezado
            panel.Children.Add(new TextBlock
            {
                Text = "LICORERÍA",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 10, 0, 5)
            });

            panel.Children.Add(new TextBlock
            {
                Text = txtDireccion.Text,
                FontSize = 9,
                HorizontalAlignment = HorizontalAlignment.Center
            });

            panel.Children.Add(new TextBlock
            {
                Text = txtTelefono.Text,
                FontSize = 9,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 10)
            });

            panel.Children.Add(new Border { Height = 2, Background = Brushes.Black, Margin = new Thickness(0, 5, 0, 10) });

            panel.Children.Add(new TextBlock
            {
                Text = "TICKET DE VENTA",
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 10)
            });

            panel.Children.Add(CreateLine("Folio:", txtFolio.Text));
            panel.Children.Add(CreateLine("Fecha:", txtFecha.Text));
            panel.Children.Add(CreateLine("Cajero:", txtCajero.Text));
            panel.Children.Add(CreateLine("Turno:", txtTurno.Text));

            panel.Children.Add(new Border { Height = 1, Background = Brushes.Gray, Margin = new Thickness(0, 10, 0, 10) });

            var productos = lstProductos.ItemsSource as List<ProductoTicket>;
            if (productos != null)
            {
                foreach (var prod in productos)
                {
                    var grid = new Grid();
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });

                    var txtCant = new TextBlock { Text = prod.Cantidad.ToString(), FontSize = 10 };
                    var txtNombre = new TextBlock { Text = prod.Nombre, FontSize = 10, TextWrapping = TextWrapping.Wrap };
                    var txtImporte = new TextBlock { Text = prod.Subtotal.ToString("C2"), FontSize = 10, HorizontalAlignment = HorizontalAlignment.Right };

                    Grid.SetColumn(txtCant, 0);
                    Grid.SetColumn(txtNombre, 1);
                    Grid.SetColumn(txtImporte, 2);

                    grid.Children.Add(txtCant);
                    grid.Children.Add(txtNombre);
                    grid.Children.Add(txtImporte);

                    panel.Children.Add(grid);
                    panel.Children.Add(new TextBlock
                    {
                        Text = $"     @ {prod.Precio:C2} c/u",
                        FontSize = 8,
                        Foreground = Brushes.Gray,
                        Margin = new Thickness(0, 0, 0, 5)
                    });
                }
            }

            panel.Children.Add(new Border { Height = 2, Background = Brushes.Black, Margin = new Thickness(0, 10, 0, 10) });

            panel.Children.Add(CreateLine("Subtotal:", txtSubtotal.Text));
            panel.Children.Add(CreateLine("IVA (16%):", txtIVA.Text));
            panel.Children.Add(CreateLine("TOTAL:", txtTotal.Text, 14, FontWeights.Bold));

            panel.Children.Add(new Border { Height = 1, Background = Brushes.Gray, Margin = new Thickness(0, 10, 0, 10) });

            panel.Children.Add(CreateLine("Método:", txtMetodoPago.Text));
            if (pnlPagoEfectivo.Visibility == Visibility.Visible)
            {
                panel.Children.Add(CreateLine("Pago con:", txtPagoCon.Text));
                panel.Children.Add(CreateLine("Cambio:", txtCambio.Text, 12, FontWeights.Bold));
            }
            panel.Children.Add(CreateLine("ID:", txtTipoID.Text, 9));

            panel.Children.Add(new TextBlock
            {
                Text = "¡Gracias por su compra!",
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 15, 0, 15)
            });

            return panel;
        }

        private Grid CreateLine(string label, string value, double fontSize = 10, FontWeight? fontWeight = null)
        {
            var grid = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });

            var lblText = new TextBlock { Text = label, FontSize = fontSize };
            var valText = new TextBlock { Text = value, FontSize = fontSize, HorizontalAlignment = HorizontalAlignment.Right };

            if (fontWeight.HasValue)
            {
                lblText.FontWeight = fontWeight.Value;
                valText.FontWeight = fontWeight.Value;
            }

            Grid.SetColumn(lblText, 0);
            Grid.SetColumn(valText, 1);

            grid.Children.Add(lblText);
            grid.Children.Add(valText);

            return grid;
        }

        private void BtnCerrar_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}
