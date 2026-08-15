using System.Text.Json;

using Xunit;

namespace TUtility.Test.CommonTest
{
    public class FilterLambdaExtensionsTests
    {
        #region Test Model

        private class TestModel
        {
            public int Id { get; set; }
            public string? Name { get; set; }
            public double Score { get; set; }
            public int? NullableAge { get; set; }
            public DateTime CreateTime { get; set; }
            public TestAddress? Address { get; set; }
        }

        private class TestAddress
        {
            public string? City { get; set; }
            public int ZipCode { get; set; }
        }

        private static List<TestModel> CreateTestData() =>
        [
            new() { Id = 1, Name = "Alice", Score = 90.5, NullableAge = 25, CreateTime = new DateTime(2024, 1, 1), Address = new() { City = "Beijing", ZipCode = 100000 } },
            new() { Id = 2, Name = "Bob", Score = 80.0, NullableAge = null, CreateTime = new DateTime(2024, 6, 15), Address = new() { City = "Shanghai", ZipCode = 200000 } },
            new() { Id = 3, Name = "Charlie", Score = 70.0, NullableAge = 30, CreateTime = new DateTime(2024, 12, 31), Address = new() { City = "Beijing", ZipCode = 100001 } },
            new() { Id = 4, Name = null, Score = 60.0, NullableAge = null, CreateTime = new DateTime(2023, 5, 20), Address = null },
            new() { Id = 5, Name = "David", Score = 95.0, NullableAge = 22, CreateTime = new DateTime(2025, 3, 10), Address = new() { City = "Shenzhen", ZipCode = 518000 } },
        ];

        #endregion

        #region Equal / NoEqual

        [Fact]
        public void Equal_Int_ShouldFilterCorrectly()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Id",
                FieldValue = JsonSerializer.SerializeToElement(1),
                ConditionalType = ConditionalType.Equal
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Single(result);
            Assert.Equal(1, result[0].Id);
        }

        [Fact]
        public void Equal_String_ShouldFilterCorrectly()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Name",
                FieldValue = JsonSerializer.SerializeToElement("Bob"),
                ConditionalType = ConditionalType.Equal
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Single(result);
            Assert.Equal("Bob", result[0].Name);
        }

        [Fact]
        public void NoEqual_ShouldFilterCorrectly()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Id",
                FieldValue = JsonSerializer.SerializeToElement(1),
                ConditionalType = ConditionalType.NoEqual
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(4, result.Count);
            Assert.DoesNotContain(result, r => r.Id == 1);
        }

        #endregion

        #region GreaterThan / GreaterThanOrEqual / LessThan / LessThanOrEqual

        [Fact]
        public void GreaterThan_ShouldFilterCorrectly()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Score",
                FieldValue = JsonSerializer.SerializeToElement(80.0),
                ConditionalType = ConditionalType.GreaterThan
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(2, result.Count);
            Assert.All(result, r => Assert.True(r.Score > 80.0));
        }

        [Fact]
        public void GreaterThanOrEqual_ShouldFilterCorrectly()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Score",
                FieldValue = JsonSerializer.SerializeToElement(80.0),
                ConditionalType = ConditionalType.GreaterThanOrEqual
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(3, result.Count);
            Assert.All(result, r => Assert.True(r.Score >= 80.0));
        }

        [Fact]
        public void LessThan_ShouldFilterCorrectly()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Score",
                FieldValue = JsonSerializer.SerializeToElement(80.0),
                ConditionalType = ConditionalType.LessThan
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(2, result.Count);
            Assert.All(result, r => Assert.True(r.Score < 80.0));
        }

        [Fact]
        public void LessThanOrEqual_ShouldFilterCorrectly()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Score",
                FieldValue = JsonSerializer.SerializeToElement(80.0),
                ConditionalType = ConditionalType.LessThanOrEqual
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(3, result.Count);
            Assert.All(result, r => Assert.True(r.Score <= 80.0));
        }

        #endregion

        #region Like / NoLike / LikeLeft / LikeRight

        [Fact]
        public void Like_ShouldFilterCorrectly()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Name",
                FieldValue = JsonSerializer.SerializeToElement("li"),
                ConditionalType = ConditionalType.Like
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(2, result.Count);
            Assert.Contains(result, r => r.Name == "Alice");
            Assert.Contains(result, r => r.Name == "Charlie");
        }

        [Fact]
        public void NoLike_ShouldFilterCorrectly()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Name",
                FieldValue = JsonSerializer.SerializeToElement("li"),
                ConditionalType = ConditionalType.NoLike
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.DoesNotContain(result, r => r.Name == "Alice");
            Assert.DoesNotContain(result, r => r.Name == "Charlie");
        }

        [Fact]
        public void LikeLeft_ShouldFilterStartsWith()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Name",
                FieldValue = JsonSerializer.SerializeToElement("Al"),
                ConditionalType = ConditionalType.LikeLeft
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Single(result);
            Assert.Equal("Alice", result[0].Name);
        }

        [Fact]
        public void LikeRight_ShouldFilterEndsWith()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Name",
                FieldValue = JsonSerializer.SerializeToElement("id"),
                ConditionalType = ConditionalType.LikeRight
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Single(result);
            Assert.Equal("David", result[0].Name);
        }

        [Fact]
        public void Like_WithComparison_ShouldFilterCaseInsensitive()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Name",
                FieldValue = JsonSerializer.SerializeToElement("LI"),
                ConditionalType = ConditionalType.Like
            };
            var func = filter.GetFilterFunc<TestModel>(StringComparison.OrdinalIgnoreCase);
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(2, result.Count);
        }

        #endregion

        #region In / NotIn

        [Fact]
        public void In_ShouldFilterCorrectly()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Id",
                FieldValue = JsonSerializer.SerializeToElement(new[] { 1, 3, 5 }),
                ConditionalType = ConditionalType.In
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(3, result.Count);
            Assert.All(result, r => Assert.Contains(r.Id, new[] { 1, 3, 5 }));
        }

        [Fact]
        public void NotIn_ShouldFilterCorrectly()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Id",
                FieldValue = JsonSerializer.SerializeToElement(new[] { 1, 3, 5 }),
                ConditionalType = ConditionalType.NotIn
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(2, result.Count);
            Assert.All(result, r => Assert.DoesNotContain(r.Id, new[] { 1, 3, 5 }));
        }

        #endregion

        #region IsNullOrEmpty / EqualNull / IsNot

        [Fact]
        public void IsNullOrEmpty_String_ShouldFilterNullValues()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Name",
                ConditionalType = ConditionalType.IsNullOrEmpty
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Single(result);
            Assert.Equal(4, result[0].Id);
        }

        [Fact]
        public void EqualNull_Nullable_ShouldFilterNullValues()
        {
            var filter = new ConditionalModel
            {
                FieldName = "NullableAge",
                ConditionalType = ConditionalType.EqualNull
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(2, result.Count);
            Assert.All(result, r => Assert.Null(r.NullableAge));
        }

        [Fact]
        public void IsNot_Nullable_ShouldFilterNonNullValues()
        {
            var filter = new ConditionalModel
            {
                FieldName = "NullableAge",
                ConditionalType = ConditionalType.IsNot
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(3, result.Count);
            Assert.All(result, r => Assert.NotNull(r.NullableAge));
        }

        #endregion

        #region InLike

        [Fact]
        public void InLike_ShouldMatchAnyContains()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Name",
                FieldValue = JsonSerializer.SerializeToElement(new[] { "ob", "vid" }),
                ConditionalType = ConditionalType.InLike
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(2, result.Count);
            Assert.Contains(result, r => r.Name == "Bob");
            Assert.Contains(result, r => r.Name == "David");
        }

        #endregion

        #region Range / RangeDate

        [Fact]
        public void Range_ShouldFilterWithinRange()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Score",
                FieldValue = JsonSerializer.SerializeToElement(new[] { 70.0, 90.0 }),
                ConditionalType = ConditionalType.Range
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(2, result.Count);
            Assert.All(result, r => Assert.True(r.Score >= 70.0 && r.Score <= 90.0));
        }

        [Fact]
        public void RangeDate_ShouldFilterWithinDateRange()
        {
            var filter = new ConditionalModel
            {
                FieldName = "CreateTime",
                FieldValue = JsonSerializer.SerializeToElement(new[] { new DateTime(2024, 1, 1), new DateTime(2024, 12, 31) }),
                ConditionalType = ConditionalType.RangeDate
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(3, result.Count);
            Assert.All(result, r => Assert.True(r.CreateTime >= new DateTime(2024, 1, 1) && r.CreateTime <= new DateTime(2024, 12, 31)));
        }

        #endregion

        #region Nullable Type

        [Fact]
        public void Equal_Nullable_ShouldFilterCorrectly()
        {
            var filter = new ConditionalModel
            {
                FieldName = "NullableAge",
                FieldValue = JsonSerializer.SerializeToElement(25),
                ConditionalType = ConditionalType.Equal
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Single(result);
            Assert.Equal(25, result[0].NullableAge);
        }

        [Fact]
        public void In_Nullable_ShouldFilterCorrectly()
        {
            var filter = new ConditionalModel
            {
                FieldName = "NullableAge",
                FieldValue = JsonSerializer.SerializeToElement(new[] { 25, 30 }),
                ConditionalType = ConditionalType.In
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(2, result.Count);
            Assert.All(result, r => Assert.NotNull(r.NullableAge));
        }

        [Fact]
        public void Range_Nullable_ShouldFilterCorrectly()
        {
            var filter = new ConditionalModel
            {
                FieldName = "NullableAge",
                FieldValue = JsonSerializer.SerializeToElement(new[] { 20, 28 }),
                ConditionalType = ConditionalType.Range
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(2, result.Count);
            Assert.All(result, r => Assert.True(r.NullableAge >= 20 && r.NullableAge <= 28));
        }

        #endregion

        #region Complex Property (Dot Notation)

        [Fact]
        public void Equal_ComplexProperty_ShouldFilterCorrectly()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Address.City",
                FieldValue = JsonSerializer.SerializeToElement("Beijing"),
                ConditionalType = ConditionalType.Equal
            };
            var func = filter.GetFilterFunc<TestModel>();
            var data = CreateTestData().Where(x => x.Address != null).ToList();
            var result = data.Where(func).ToList();
            Assert.Equal(2, result.Count);
            Assert.All(result, r => Assert.Equal("Beijing", r.Address!.City));
        }

        [Fact]
        public void GreaterThan_ComplexProperty_ShouldFilterCorrectly()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Address.ZipCode",
                FieldValue = JsonSerializer.SerializeToElement(150000),
                ConditionalType = ConditionalType.GreaterThan
            };
            var func = filter.GetFilterFunc<TestModel>();
            var data = CreateTestData().Where(x => x.Address != null).ToList();
            var result = data.Where(func).ToList();
            Assert.Equal(2, result.Count);
        }

        #endregion

        #region WhereType (And / Or) with ConditionalModels

        [Fact]
        public void ConditionalModels_And_ShouldCombineFilters()
        {
            var filter = new ConditionalModel
            {
                WhereType = WhereType.And,
                ConditionalModels =
                [
                    new ConditionalModel
                    {
                        FieldName = "Score",
                        FieldValue = JsonSerializer.SerializeToElement(70.0),
                        ConditionalType = ConditionalType.GreaterThanOrEqual
                    },
                    new ConditionalModel
                    {
                        FieldName = "Score",
                        FieldValue = JsonSerializer.SerializeToElement(90.0),
                        ConditionalType = ConditionalType.LessThanOrEqual
                    }
                ]
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(2, result.Count);
            Assert.All(result, r => Assert.True(r.Score >= 70.0 && r.Score <= 90.0));
        }

        [Fact]
        public void ConditionalModels_Or_ShouldCombineFilters()
        {
            var filter = new ConditionalModel
            {
                WhereType = WhereType.Or,
                ConditionalModels =
                [
                    new ConditionalModel
                    {
                        FieldName = "Id",
                        FieldValue = JsonSerializer.SerializeToElement(1),
                        ConditionalType = ConditionalType.Equal
                    },
                    new ConditionalModel
                    {
                        FieldName = "Id",
                        FieldValue = JsonSerializer.SerializeToElement(5),
                        ConditionalType = ConditionalType.Equal
                    }
                ]
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(2, result.Count);
            Assert.Contains(result, r => r.Id == 1);
            Assert.Contains(result, r => r.Id == 5);
        }

        #endregion

        #region Custom

        [Fact]
        public void Custom_ShouldAlwaysReturnTrue()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Id",
                FieldValue = JsonSerializer.SerializeToElement(999),
                ConditionalType = ConditionalType.Custom
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(5, result.Count);
        }

        #endregion

        #region Lambda Expression

        [Fact]
        public void GetFilterLambda_ShouldReturnValidExpression()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Id",
                FieldValue = JsonSerializer.SerializeToElement(3),
                ConditionalType = ConditionalType.Equal
            };
            var lambda = filter.GetFilterLambda<TestModel>();
            Assert.NotNull(lambda);
            var compiled = lambda.Compile();
            var result = CreateTestData().Where(compiled).ToList();
            Assert.Single(result);
            Assert.Equal(3, result[0].Id);
        }

        #endregion

        #region Empty / Default Filters

        [Fact]
        public void EmptyFieldName_ShouldReturnAllItems()
        {
            var filter = new ConditionalModel
            {
                FieldName = "",
                FieldValue = JsonSerializer.SerializeToElement(1),
                ConditionalType = ConditionalType.Equal
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(5, result.Count);
        }

        [Fact]
        public void NullFieldValue_ShouldReturnAllItems()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Id",
                FieldValue = null,
                ConditionalType = ConditionalType.Equal
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(5, result.Count);
        }

        #endregion

        #region Null-Safety for String Operations

        [Fact]
        public void Like_NullName_ShouldNotThrow()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Name",
                FieldValue = JsonSerializer.SerializeToElement("li"),
                ConditionalType = ConditionalType.Like
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.DoesNotContain(result, r => r.Name == null);
        }

        [Fact]
        public void NoLike_NullName_ShouldNotThrow()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Name",
                FieldValue = JsonSerializer.SerializeToElement("ob"),
                ConditionalType = ConditionalType.NoLike
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.DoesNotContain(result, r => r.Name == "Bob");
        }

        [Fact]
        public void LikeLeft_NullName_ShouldNotThrow()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Name",
                FieldValue = JsonSerializer.SerializeToElement("Al"),
                ConditionalType = ConditionalType.LikeLeft
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Single(result);
            Assert.DoesNotContain(result, r => r.Name == null);
        }

        [Fact]
        public void LikeRight_NullName_ShouldNotThrow()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Name",
                FieldValue = JsonSerializer.SerializeToElement("id"),
                ConditionalType = ConditionalType.LikeRight
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Single(result);
            Assert.DoesNotContain(result, r => r.Name == null);
        }

        [Fact]
        public void InLike_NullName_ShouldNotThrow()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Name",
                FieldValue = JsonSerializer.SerializeToElement(new[] { "ob", "vid" }),
                ConditionalType = ConditionalType.InLike
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.DoesNotContain(result, r => r.Name == null);
        }

        #endregion

        #region StringComparison for LikeLeft / LikeRight

        [Fact]
        public void LikeLeft_WithComparison_ShouldFilterCaseInsensitive()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Name",
                FieldValue = JsonSerializer.SerializeToElement("al"),
                ConditionalType = ConditionalType.LikeLeft
            };
            var func = filter.GetFilterFunc<TestModel>(StringComparison.OrdinalIgnoreCase);
            var result = CreateTestData().Where(func).ToList();
            Assert.Single(result);
            Assert.Equal("Alice", result[0].Name);
        }

        [Fact]
        public void LikeRight_WithComparison_ShouldFilterCaseInsensitive()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Name",
                FieldValue = JsonSerializer.SerializeToElement("ID"),
                ConditionalType = ConditionalType.LikeRight
            };
            var func = filter.GetFilterFunc<TestModel>(StringComparison.OrdinalIgnoreCase);
            var result = CreateTestData().Where(func).ToList();
            Assert.Single(result);
            Assert.Equal("David", result[0].Name);
        }

        #endregion

        #region In / NotIn with String Type

        [Fact]
        public void In_String_ShouldFilterCorrectly()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Name",
                FieldValue = JsonSerializer.SerializeToElement(new[] { "Alice", "David" }),
                ConditionalType = ConditionalType.In
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(2, result.Count);
            Assert.Contains(result, r => r.Name == "Alice");
            Assert.Contains(result, r => r.Name == "David");
        }

        [Fact]
        public void NotIn_String_ShouldFilterCorrectly()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Name",
                FieldValue = JsonSerializer.SerializeToElement(new[] { "Alice", "Bob", "Charlie" }),
                ConditionalType = ConditionalType.NotIn
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Contains(result, r => r.Name == "David");
        }

        #endregion

        #region EqualNull / IsNot on String

        [Fact]
        public void EqualNull_String_ShouldFilterNullValues()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Name",
                ConditionalType = ConditionalType.EqualNull
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Single(result);
            Assert.Equal(4, result[0].Id);
        }

        [Fact]
        public void IsNot_String_ShouldFilterNonNullValues()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Name",
                ConditionalType = ConditionalType.IsNot
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(4, result.Count);
            Assert.DoesNotContain(result, r => r.Name == null);
        }

        #endregion

        #region IsNullOrEmpty on Reference Type

        [Fact]
        public void EqualNull_ReferenceType_ShouldFilterNullValues()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Address",
                ConditionalType = ConditionalType.EqualNull
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Single(result);
            Assert.Equal(4, result[0].Id);
        }

        [Fact]
        public void IsNot_ReferenceType_ShouldFilterNonNullValues()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Address",
                ConditionalType = ConditionalType.IsNot
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            Assert.Equal(4, result.Count);
            Assert.DoesNotContain(result, r => r.Address == null);
        }

        #endregion

        #region Invalid Property Name

        [Fact]
        public void InvalidFieldName_ShouldThrow()
        {
            var filter = new ConditionalModel
            {
                FieldName = "NonExistentProperty",
                FieldValue = JsonSerializer.SerializeToElement(1),
                ConditionalType = ConditionalType.Equal
            };
            Assert.Throws<InvalidOperationException>(() => filter.GetFilterFunc<TestModel>());
        }

        [Fact]
        public void InvalidComplexFieldName_ShouldThrow()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Address.NonExistent",
                FieldValue = JsonSerializer.SerializeToElement("test"),
                ConditionalType = ConditionalType.Equal
            };
            Assert.Throws<InvalidOperationException>(() => filter.GetFilterFunc<TestModel>());
        }

        #endregion

        #region Nested ConditionalModels

        [Fact]
        public void NestedConditionalModels_ShouldCombineCorrectly()
        {
            // (Score >= 80 AND Score <= 95) OR (Id == 4)
            var filter = new ConditionalModel
            {
                WhereType = WhereType.Or,
                ConditionalModels =
                [
                    new ConditionalModel
                    {
                        WhereType = WhereType.And,
                        ConditionalModels =
                        [
                            new ConditionalModel
                            {
                                FieldName = "Score",
                                FieldValue = JsonSerializer.SerializeToElement(80.0),
                                ConditionalType = ConditionalType.GreaterThanOrEqual
                            },
                            new ConditionalModel
                            {
                                FieldName = "Score",
                                FieldValue = JsonSerializer.SerializeToElement(95.0),
                                ConditionalType = ConditionalType.LessThanOrEqual
                            }
                        ]
                    },
                    new ConditionalModel
                    {
                        FieldName = "Id",
                        FieldValue = JsonSerializer.SerializeToElement(4),
                        ConditionalType = ConditionalType.Equal
                    }
                ]
            };
            var func = filter.GetFilterFunc<TestModel>();
            var result = CreateTestData().Where(func).ToList();
            // Score 80..95: Alice(90.5), Bob(80.0), David(95.0) = 3; plus Id==4: Charlie(60.0) = 1 => total 4
            Assert.Equal(4, result.Count);
            Assert.Contains(result, r => r.Id == 4);
            Assert.Contains(result, r => r.Name == "Alice");
        }

        #endregion

        #region Complex Property with String Operations

        [Fact]
        public void Like_ComplexProperty_ShouldFilterCorrectly()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Address.City",
                FieldValue = JsonSerializer.SerializeToElement("hen"),
                ConditionalType = ConditionalType.Like
            };
            var func = filter.GetFilterFunc<TestModel>();
            var data = CreateTestData().Where(x => x.Address != null).ToList();
            var result = data.Where(func).ToList();
            Assert.Single(result);
            Assert.Equal("Shenzhen", result[0].Address!.City);
        }

        [Fact]
        public void In_ComplexProperty_ShouldFilterCorrectly()
        {
            var filter = new ConditionalModel
            {
                FieldName = "Address.City",
                FieldValue = JsonSerializer.SerializeToElement(new[] { "Beijing", "Shenzhen" }),
                ConditionalType = ConditionalType.In
            };
            var func = filter.GetFilterFunc<TestModel>();
            var data = CreateTestData().Where(x => x.Address != null).ToList();
            var result = data.Where(func).ToList();
            Assert.Equal(3, result.Count);
        }

        #endregion
    }
}
