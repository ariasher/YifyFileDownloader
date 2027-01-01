using System.Linq.Expressions;

namespace YifyCommon.Extensions;

public static class ExpressionExtensions
{
    public static Expression<Func<T, bool>> And<T>(
        this Expression<Func<T, bool>> first, Expression<Func<T, bool>> second) =>
        Combine(first, second, Expression.AndAlso);

    public static Expression<Func<T, bool>> Or<T>(
        this Expression<Func<T, bool>> first, Expression<Func<T, bool>> second) =>
        Combine(first, second, Expression.OrElse);

    private static Expression<Func<T, bool>> Combine<T>(
        Expression<Func<T, bool>> first, Expression<Func<T, bool>> second,
        Func<Expression, Expression, BinaryExpression> combine)
    {
        var right = new ReplaceParameter(second.Parameters[0], first.Parameters[0]).Visit(second.Body)!;
        return Expression.Lambda<Func<T, bool>>(combine(first.Body, right), first.Parameters[0]);
    }

    private sealed class ReplaceParameter(ParameterExpression source, ParameterExpression replacement) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) =>
            node == source ? replacement : base.VisitParameter(node);
    }
}
