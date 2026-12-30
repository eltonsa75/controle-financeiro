using System;
using System.Threading;
using System.Threading.Tasks;

using FinanceiroApi.Services;

namespace Financeiro.Api.Tests.Infrastructure
{
    public sealed class MotorEquivalenciaSimulado
        : IMotorEquivalenciaService
    {
        private readonly Func<
            string?,
            string?,
            CancellationToken,
            Task<ResultadoMotorEquivalencia>> _avaliar;

        public MotorEquivalenciaSimulado(
            Func<
                string?,
                string?,
                CancellationToken,
                Task<ResultadoMotorEquivalencia>>?
                    avaliar = null
        )
        {
            _avaliar = avaliar
                ?? ((_, _, _) => Task.FromResult(
                    new ResultadoMotorEquivalencia(
                        false,
                        "motor_indisponivel",
                        null
                    )
                ));
        }

        public Task<ResultadoMotorEquivalencia>
            AvaliarAsync(
                string? descricaoA,
                string? descricaoB,
                CancellationToken cancellationToken = default
            )
        {
            return _avaliar(
                descricaoA,
                descricaoB,
                cancellationToken
            );
        }
    }
}