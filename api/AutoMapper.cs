using AutoMapper;
using DTOs;
using entiti;

namespace api
{
    public class AutoMapper:Profile
    {
        public AutoMapper()
        {
            CreateMap<Category,DtoCategoryPresentation>();
            CreateMap<Order, DtoOrderForCreate>().ReverseMap();
            CreateMap<Order, DtoOrderPresentation>();
            CreateMap<OrderItem, DtoOrderItemForOrder>().ReverseMap();
            CreateMap<OrderItem, DtoOrderItemPresentation>();
            CreateMap<Product, DtoProductPresentation>();
            CreateMap<User, DtoUser>();
            CreateMap<User, DtoUserPresentation>();
            CreateMap<DtoUserForCreate, User>();
            CreateMap<DtoUserForUpdate, User>();
            CreateMap<DtoLoginUser, User>();
        }
    }
}
