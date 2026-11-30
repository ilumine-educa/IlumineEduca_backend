namespace IlumineEduca_backend.Services
{
    public class ConteudoBloqueadoException : Exception
    {
        public ConteudoBloqueadoException()
            : base("Conteúdo bloqueado pela política de segurança.")
        {
        }
    }
}
