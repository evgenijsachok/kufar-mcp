using KufarMcp.Infrastructure;

namespace KufarMcp.Tests;

public class AccountMapperTests
{
    [Fact]
    public void My_ad_prices_use_kopecks_only_for_byn()
    {
        var ad = AccountMapper.MyAd(Fixture.Load("my-items.json")["ads"]![0]!);

        // my-items differs from search: price_byn is in kopecks, price_usd is whole dollars.
        Assert.Equal(200m, ad["price_byn"]!.GetValue<decimal>());
        Assert.Equal(67m, ad["price_usd"]!.GetValue<decimal>());
    }

    [Fact]
    public void My_ad_maps_statistics_dates_and_permissions()
    {
        var ad = AccountMapper.MyAd(Fixture.Load("my-items.json")["ads"]![0]!);

        Assert.Equal(1000000002, ad["id"]!.GetValue<long>());
        Assert.Equal("active", ad["status"]!.ToString());
        Assert.Equal("Авто и запчасти / Шины, диски", ad["category"]!.ToString());
        Assert.Equal(19m, ad["days_left"]!.GetValue<decimal>());
        Assert.Equal("2026-11-23T10:08:06.275982Z", ad["expires_at"]!.ToString());

        var stats = ad["stats"]!;
        Assert.Equal(24, stats["views"]!.GetValue<int>());
        Assert.Equal(0, stats["phone_reveals"]!.GetValue<int>());
        Assert.Equal(1, stats["favorites"]!.GetValue<int>());

        Assert.False(ad["can_prolong"]!.GetValue<bool>());
        Assert.True(ad["can_delete"]!.GetValue<bool>());
        Assert.Equal(2, ad["photos"]!.GetValue<int>());
    }

    [Fact]
    public void My_ad_links_to_the_public_item_page()
    {
        var ad = AccountMapper.MyAd(Fixture.Load("my-items.json")["ads"]![0]!);
        Assert.Equal("https://www.kufar.by/item/1000000002", ad["link"]!.ToString());
    }

    [Fact]
    public void My_ad_never_exposes_account_contact_data()
    {
        var json = AccountMapper.MyAd(Fixture.Load("my-items.json")["ads"]![0]!).ToJsonString(Json.Compact);

        Assert.DoesNotContain("owner@example.com", json);
        Assert.DoesNotContain("375290000000", json);
        Assert.DoesNotContain("Владелец", json);
    }

    [Fact]
    public void Conversation_maps_ad_participant_and_last_message()
    {
        var c = AccountMapper.Conversation(Fixture.Load("messages.json")["conversation_info"]!);

        Assert.Equal("00000000-0000-0000-0000-000000000001", c["id"]!.ToString());
        Assert.Equal(90m, c["ad"]!["price_byn"]!.GetValue<decimal>());
        Assert.Equal("Офисный стул", c["ad"]!["title"]!.ToString());
        Assert.Equal("Пользователь", c["participant"]!.ToString());
        Assert.Equal(1, c["unseen"]!.GetValue<int>());
        Assert.Equal("Ещё актуально?", c["last_message"]!["text"]!.ToString());
        Assert.False(c["last_message"]!["mine"]!.GetValue<bool>());
    }

    [Fact]
    public void Messages_keep_order_and_flag_only_deleted_ones()
    {
        var messages = AccountMapper.Map(Fixture.Load("messages.json")["messages"], AccountMapper.Message);

        Assert.Equal(2, messages.Count);
        Assert.Equal("m2", messages[0]!["id"]!.ToString());
        Assert.False(messages[0]!.AsObject().ContainsKey("deleted"));
        Assert.True(messages[1]!["deleted"]!.GetValue<bool>());
        Assert.True(messages[1]!["mine"]!.GetValue<bool>());
    }

    [Fact]
    public void Map_tolerates_missing_list() =>
        Assert.Empty(AccountMapper.Map(null, AccountMapper.Message));
}
