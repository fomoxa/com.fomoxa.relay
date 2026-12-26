using System;
using System.Globalization;
using System.Text;

namespace Fomoxa.Relay
{
    public interface IPlayerDataFormat
    {
        byte[] Write(object value);

        object? Read(byte[] value, Type type);
    }

    internal static class PlayerDataFormat
    {
        private const NumberStyles WholeNumber = NumberStyles.AllowLeadingSign | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite;

        public static IPlayerDataFormat? Default { get; set; }

        public static byte[] Write(IPlayerDataFormat? chosen, object value)
        {
            IPlayerDataFormat format = Of(chosen);
            return format.Write(value) ?? throw new InvalidOperationException($"{format.GetType().Name} wrote nothing for a {value.GetType().Name}");
        }

        public static T Read<T>(IPlayerDataFormat? chosen, PlayerDataItem item)
            where T : class
        {
            IPlayerDataFormat format = Of(chosen);
            object? read;
            try
            {
                read = format.Read(item.Value, typeof(T));
            }
            catch (Exception odd) when (!(odd is InvalidOperationException))
            {
                throw Wrong(item, $"a {typeof(T).Name}", odd);
            }

            return read as T ?? throw Wrong(item, $"a {typeof(T).Name}");
        }

        public static byte[] Write(long number) => Encoding.ASCII.GetBytes(number.ToString(CultureInfo.InvariantCulture));

        public static long ReadNumber(PlayerDataItem item) =>
            long.TryParse(Encoding.UTF8.GetString(item.Value), WholeNumber, CultureInfo.InvariantCulture, out long number)
                ? number
                : throw Wrong(item, "a whole number");

        private static IPlayerDataFormat Of(IPlayerDataFormat? chosen) =>
            chosen ?? Default ?? throw new InvalidOperationException($"outside Unity the store does not know how to write an object; give it an {nameof(IPlayerDataFormat)} with {nameof(PlayerDataStore)}.{nameof(PlayerDataStore.Format)}");

        private static PlayerDataException Wrong(PlayerDataItem item, string expected, Exception? cause = null) =>
            new PlayerDataException(PlayerDataErrorCode.WrongFormat, $"the item {item.Group}/{item.Name} of {item.Slot.Owner} is not {expected}", cause: cause);
    }
}
