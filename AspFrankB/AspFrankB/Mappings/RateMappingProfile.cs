using AspFrankB.Data;
using AspFrankB.DTOs;
using AspFrankB.Entity;
using AutoMapper;

namespace AspFrankB.Mappings
{
    /// <summary>
    /// Perfil de AutoMapper que centraliza las conversiones entre:
    /// - DTOs de entrada/salida y entidades de base de datos.
    /// - Modelos planos de Frankfurter v2 y entidades de dominio.
    /// Normaliza códigos de moneda a mayúsculas y limpia espacios para evitar inconsistencias.
    /// </summary>

    public class RateMappingProfile : Profile
    {
        public RateMappingProfile()
        {
            // Entidad <-> DTOs
            CreateMap<ExchangeRate, ExchangeRateDto>();

            CreateMap<CreateExchangeRateDto, ExchangeRate>()
                .ForMember(dest => dest.Id, opt => opt.Ignore())
                .ForMember(dest => dest.BaseCurrency, opt => opt.MapFrom(src => src.BaseCurrency.Trim().ToUpperInvariant()))
                .ForMember(dest => dest.TargetCurrency, opt => opt.MapFrom(src => src.TargetCurrency.Trim().ToUpperInvariant()))
                .ForMember(dest => dest.Date, opt => opt.MapFrom(src => src.Date.Date))
                .ForMember(dest => dest.ProviderKey, opt => opt.MapFrom(src =>
                    string.IsNullOrWhiteSpace(src.ProviderKey) ? null : src.ProviderKey.Trim().ToUpperInvariant()))
                .ForMember(dest => dest.BaseCurrencyObj, opt => opt.Ignore())
                .ForMember(dest => dest.TargetCurrencyObj, opt => opt.Ignore())
                .ForMember(dest => dest.ProviderObj, opt => opt.Ignore());

            // Frankfurter v2 -> Entidades
            CreateMap<FrankfurterRateItem, ExchangeRate>()
                .ForMember(dest => dest.Id, opt => opt.Ignore())
                .ForMember(dest => dest.BaseCurrency, opt => opt.MapFrom(src => src.Base.Trim().ToUpperInvariant()))
                .ForMember(dest => dest.TargetCurrency, opt => opt.MapFrom(src => src.Quote.Trim().ToUpperInvariant()))
                .ForMember(dest => dest.Rate, opt => opt.MapFrom(src => src.Rate))
                .ForMember(dest => dest.Date, opt => opt.MapFrom(src => DateTime.Parse(src.Date).Date))
                .ForMember(dest => dest.ProviderKey, opt => opt.Ignore())
                .ForMember(dest => dest.BaseCurrencyObj, opt => opt.Ignore())
                .ForMember(dest => dest.TargetCurrencyObj, opt => opt.Ignore())
                .ForMember(dest => dest.ProviderObj, opt => opt.Ignore());

            CreateMap<FrankfurterCurrencyItem, Currency>()
                .ForMember(dest => dest.Id, opt => opt.Ignore())
                .ForMember(dest => dest.Symbol, opt => opt.MapFrom(src => src.IsoCode.Trim().ToUpperInvariant()))
                .ForMember(dest => dest.Name, opt => opt.MapFrom(src => src.Name.Trim()))
                .ForMember(dest => dest.IsoNumeric, opt => opt.MapFrom(src => src.IsoNumeric))
                .ForMember(dest => dest.SubunitToUnit, opt => opt.MapFrom(src => src.SubunitToUnit > 0 ? src.SubunitToUnit : 100))
                .ForMember(dest => dest.IsActive, opt => opt.MapFrom(_ => true))
                .ForMember(dest => dest.RatesFrom, opt => opt.Ignore())
                .ForMember(dest => dest.RatesTo, opt => opt.Ignore());
        }
    }
}