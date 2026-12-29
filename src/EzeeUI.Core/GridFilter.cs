using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;

namespace EzeeUI.Core
{
    public enum GridValueKind { Text, Number, Date, Boolean }
    public enum GridFilterOperator { Contains, StartsWith, Equals, NotEquals, GreaterOrEqual, LessOrEqual, Between, IsNull, IsNotNull }
    /// <summary>Typed scalar filter. Wire values are invariant strings; application adapters must map fields to authorized server expressions.</summary>
    public sealed class GridFilter
    {
        public GridFilter(string columnKey, GridValueKind kind, GridFilterOperator operation, string value = null, string secondValue = null)
        {
            GridQuery.ValidateKey(columnKey, nameof(columnKey));
            if (!Enum.IsDefined(typeof(GridValueKind), kind) || !Enum.IsDefined(typeof(GridFilterOperator), operation))
                throw new ArgumentException("Invalid filter type or operation.");
            if (!Supports(kind, operation)) throw new ArgumentException("Operator is not supported for this value kind.");
            var noValue = operation == GridFilterOperator.IsNull || operation == GridFilterOperator.IsNotNull;
            if (noValue)
            {
                if (value != null || secondValue != null) throw new ArgumentException("Null operators take no values.");
            }
            else
            {
                ValidateValue(kind, value);
                if (operation == GridFilterOperator.Between)
                {
                    ValidateValue(kind, secondValue);
                    if (kind == GridValueKind.Number && decimal.Parse(value, CultureInfo.InvariantCulture)>decimal.Parse(secondValue, CultureInfo.InvariantCulture)
                        || kind == GridValueKind.Date && string.CompareOrdinal(value,secondValue)>0) throw new ArgumentException("Range start must not exceed range end.");
                }
                else if (secondValue != null) throw new ArgumentException("This operator takes only one value.");
            }
            ColumnKey=columnKey; Kind=kind; Operation=operation; Value=value; SecondValue=secondValue;
        }
        public string ColumnKey { get; }
        public GridValueKind Kind { get; }
        public GridFilterOperator Operation { get; }
        public string Value { get; }
        public string SecondValue { get; }
        public static bool Supports(GridValueKind kind,GridFilterOperator op)
        {
            if (op==GridFilterOperator.IsNull||op==GridFilterOperator.IsNotNull||op==GridFilterOperator.Equals) return true;
            if(kind==GridValueKind.Text)return op==GridFilterOperator.Contains||op==GridFilterOperator.StartsWith||op==GridFilterOperator.NotEquals;
            if(kind==GridValueKind.Number||kind==GridValueKind.Date)return op==GridFilterOperator.NotEquals||op==GridFilterOperator.GreaterOrEqual||op==GridFilterOperator.LessOrEqual||op==GridFilterOperator.Between;
            return false;
        }
        private static void ValidateValue(GridValueKind kind,string value)
        {
            if (value==null||value.Length>512) throw new ArgumentException("Missing or oversized filter value.");
            decimal number; DateTime date;
            if(kind==GridValueKind.Number && (!System.Text.RegularExpressions.Regex.IsMatch(value,@"^-?\d+(\.\d+)?$")||!decimal.TryParse(value,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out number))) throw new ArgumentException("Number filters use invariant decimal syntax.");
            if(kind==GridValueKind.Date && !DateTime.TryParseExact(value,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date))throw new ArgumentException("Date filters use yyyy-MM-dd.");
            if(kind==GridValueKind.Boolean && value!="true" && value!="false")throw new ArgumentException("Boolean filters are true or false.");
        }
    }

    public sealed class GridFieldPolicy
    {
        private readonly HashSet<GridFilterOperator> _operators;
        public GridFieldPolicy(GridValueKind kind, bool sortable, bool globalSearchable, IEnumerable<GridFilterOperator> permittedOperators)
        {
            if(!Enum.IsDefined(typeof(GridValueKind),kind)||globalSearchable&&kind!=GridValueKind.Text)throw new ArgumentException("Only text fields may participate in global search.");
            Kind=kind; Sortable=sortable; GlobalSearchable=globalSearchable;
            _operators=new HashSet<GridFilterOperator>(permittedOperators??Enumerable.Empty<GridFilterOperator>());
            if(_operators.Any(x=>!Enum.IsDefined(typeof(GridFilterOperator),x)||!GridFilter.Supports(kind,x)))throw new ArgumentException("Invalid filter policy.");
        }
        public GridValueKind Kind {get;}
        public bool Sortable {get;}
        public bool GlobalSearchable {get;}
        public bool Allows(GridFilterOperator operation)=>_operators.Contains(operation);
    }

    /// <summary>Server-side field/operation allowlist. Never pass raw keys into query text. Authorization and index design are application responsibilities.</summary>
    public sealed class GridQueryPolicy
    {
        private readonly Dictionary<string,GridFieldPolicy> _fields;
        public GridQueryPolicy(Dictionary<string,GridFieldPolicy> fields)
        {
            if(fields==null)throw new ArgumentNullException(nameof(fields));
            _fields=new Dictionary<string,GridFieldPolicy>(fields,StringComparer.Ordinal);
            foreach(var item in _fields){GridQuery.ValidateKey(item.Key,nameof(fields));if(item.Value==null)throw new ArgumentException("Null field policy.");}
        }
        public GridQuery Validate(GridQuery query)
        {
            if(query==null)throw new ArgumentNullException(nameof(query));
            GridFieldPolicy field;
            if(query.SortKey!=null&&(!_fields.TryGetValue(query.SortKey,out field)||!field.Sortable))throw new ArgumentException("Sort field not authorized.");
            if(!string.IsNullOrWhiteSpace(query.Search)&&query.SearchFields.Count==0)throw new ArgumentException("Global search requires explicitly authorized text fields.");
            foreach(var key in query.SearchFields)
                if(!_fields.TryGetValue(key,out field)||!field.GlobalSearchable)throw new ArgumentException("Global search field not authorized.");
            foreach(var filter in query.Filters)
                if(!_fields.TryGetValue(filter.ColumnKey,out field)||field.Kind!=filter.Kind||!field.Allows(filter.Operation))throw new ArgumentException("Column filter not authorized.");
            return query;
        }
    }
}
